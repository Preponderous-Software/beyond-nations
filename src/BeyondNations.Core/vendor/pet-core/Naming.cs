using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PetCore
{
    /// <summary>Naming settings (SPEC section 8). Defaults suit a name shown over a pet's head.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class NameRules
    {
        public static readonly NameRules Default = new NameRules();

        public int MaxLength = 16;
        /// <summary>Characters allowed besides letters and digits.</summary>
        public string ExtraChars = " '-";
        /// <summary>Names refused whatever their case (they clash with command words).</summary>
        public string[] Reserved = { "cancel" };
        /// <summary>Default-name template; {owner} is replaced with the owner's display name.</summary>
        public string DefaultTemplate = "{owner}'s pet";
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum NameResult { Ok, Empty, TooLong, Reserved, Taken }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Naming
    {
        /// <summary>Keeps letters (Unicode L*), digits (Nd) and the rule's extra characters, then trims spaces.</summary>
        public static string Sanitize(string raw, NameRules rules = null)
        {
            rules = rules ?? NameRules.Default;
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            var sb = new StringBuilder();
            foreach (char c in raw)
                if (Allowed(c, rules)) sb.Append(c);
            return sb.ToString().Trim(' ');
        }

        /// <summary>A name as stored and shown: sanitised, cut to MaxLength, trimmed again. Used when loading.</summary>
        public static string Clean(string raw, NameRules rules = null)
        {
            rules = rules ?? NameRules.Default;
            string s = Sanitize(raw, rules);
            if (s.Length > rules.MaxLength) s = s.Substring(0, rules.MaxLength).Trim(' ');
            return s;
        }

        /// <summary>
        /// Checks a name a player typed: sanitised, then refused when empty, longer than MaxLength,
        /// reserved, or already used by another of the owner's pets (case-insensitive).
        /// </summary>
        public static NameResult Validate(string raw, ICollection<string> taken, out string name, NameRules rules = null)
        {
            rules = rules ?? NameRules.Default;
            name = Sanitize(raw, rules);
            if (name.Length == 0) return NameResult.Empty;
            if (name.Length > rules.MaxLength) return NameResult.TooLong;
            foreach (string r in rules.Reserved)
                if (SameName(r, name)) return NameResult.Reserved;
            if (taken != null)
                foreach (string t in taken)
                    if (SameName(t, name)) return NameResult.Taken;
            return NameResult.Ok;
        }

        /// <summary>The template with the owner's name put in, then cleaned.</summary>
        public static string DefaultName(string ownerName, NameRules rules = null)
        {
            rules = rules ?? NameRules.Default;
            return Clean(rules.DefaultTemplate.Replace("{owner}", ownerName ?? string.Empty), rules);
        }

        /// <summary>
        /// Up to <paramref name="count"/> names from <paramref name="pool"/>, skipping taken ones
        /// (all of the pool when every name is taken), shuffled by a seeded Fisher-Yates.
        /// </summary>
        public static List<string> Suggest(IList<string> pool, int count, int seed, ICollection<string> taken)
        {
            var free = new List<string>();
            foreach (string n in pool)
            {
                bool used = false;
                if (taken != null)
                    foreach (string t in taken)
                        if (SameName(t, n)) { used = true; break; }
                if (!used) free.Add(n);
            }
            if (free.Count == 0) free.AddRange(pool);
            var rng = new PetRandom(seed);
            for (int i = free.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                string tmp = free[i];
                free[i] = free[j];
                free[j] = tmp;
            }
            if (count < 0) count = 0;
            if (free.Count > count) free.RemoveRange(count, free.Count - count);
            return free;
        }

        public static bool SameName(string a, string b) =>
            string.Equals((a ?? string.Empty).ToLowerInvariant(), (b ?? string.Empty).ToLowerInvariant(), StringComparison.Ordinal);

        private static bool Allowed(char c, NameRules rules)
        {
            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
            switch (cat)
            {
                case UnicodeCategory.UppercaseLetter:
                case UnicodeCategory.LowercaseLetter:
                case UnicodeCategory.TitlecaseLetter:
                case UnicodeCategory.ModifierLetter:
                case UnicodeCategory.OtherLetter:
                case UnicodeCategory.DecimalDigitNumber:
                    return true;
            }
            return rules.ExtraChars.IndexOf(c) >= 0;
        }
    }

    /// <summary>Pet and player ids (SPEC section 2.1).</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Ids
    {
        public const int MaxLength = 64;

        /// <summary>Keeps letters, digits, '_' and '-', at most 64 characters. Safe in file names and wire lines.</summary>
        public static string Safe(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? string.Empty)
            {
                if (sb.Length >= MaxLength) break;
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>A new id: "p" + 6 lower-case hex digits of rng.NextInt(0xFFFFFF), drawn again while taken.</summary>
        public static string NewId(PetRandom rng, ICollection<string> taken)
        {
            while (true)
            {
                string id = "p" + rng.NextInt(0xFFFFFF).ToString("x6", CultureInfo.InvariantCulture);
                if (taken == null || !taken.Contains(id)) return id;
            }
        }

        /// <summary>A free-text field (kind, look key): letters, digits, '.', '-', '_' only.</summary>
        public static string Field(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? string.Empty)
                if (char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_') sb.Append(c);
            return sb.ToString();
        }
    }
}
