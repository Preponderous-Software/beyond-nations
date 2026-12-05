using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PetCore
{
    /// <summary>
    /// The one-line roster a player sends so other players can show their pets (SPEC section 11):
    /// <c>HEADER|owner|pet;pet;...</c>, each pet <c>id,kind,mode,name,home,happiness,stay</c> where mode
    /// is one wire letter, happiness a whole number (half-to-even) and stay <c>x:y:z</c> (one decimal)
    /// or <c>-</c>. Strict about the header, lenient about pets: a bad pet is skipped. A pet with more
    /// than seven fields (a newer writer) is read for its first seven.
    /// </summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Roster
    {
        public const string DefaultHeader = "PC1";
        public const int MaxLength = 1024;
        public const int DefaultMaxPets = 4;

        public static string Encode(string header, string owner, IList<PetRecord> pets, int maxPets = DefaultMaxPets)
        {
            var sb = new StringBuilder();
            sb.Append(header).Append('|').Append(Ids.Safe(owner)).Append('|');
            int n = 0;
            foreach (PetRecord p in pets)
            {
                if (n >= maxPets) break;
                if (n++ > 0) sb.Append(';');
                sb.Append(Ids.Safe(p.Id)).Append(',')
                  .Append(Ids.Field(p.Kind)).Append(',')
                  .Append(PetModes.Char(p.Mode)).Append(',')
                  .Append(Naming.Clean(p.Name)).Append(',')
                  .Append(Ids.Safe(p.Home)).Append(',')
                  .Append(RoundHalfEven(p.Happiness).ToString(CultureInfo.InvariantCulture)).Append(',');
                if (p.HasStay)
                    sb.Append(F1(p.Stay.X)).Append(':').Append(F1(p.Stay.Y)).Append(':').Append(F1(p.Stay.Z));
                else
                    sb.Append('-');
            }
            return sb.ToString();
        }

        public static bool TryDecode(string header, string line, out string owner, out List<PetRecord> pets, int maxPets = DefaultMaxPets)
        {
            owner = null;
            pets = null;
            if (string.IsNullOrEmpty(line) || line.Length > MaxLength) return false;
            string[] parts = line.Split('|');
            if (parts.Length != 3 || parts[0] != header) return false;
            string who = Ids.Safe(parts[1]);
            if (who.Length == 0) return false;
            owner = who;
            pets = new List<PetRecord>();
            if (parts[2].Length == 0) return true;
            foreach (string item in parts[2].Split(';'))
            {
                if (pets.Count >= maxPets) break;
                string[] f = item.Split(',');
                if (f.Length < 7) continue;
                var p = new PetRecord
                {
                    Id = Ids.Safe(f[0]),
                    Owner = who,
                    Kind = Ids.Field(f[1]),
                    Mode = PetModes.Parse(f[2], PetMode.Follow),
                    Name = Naming.Clean(f[3]),
                    Home = Ids.Safe(f[4]),
                };
                if (p.Id.Length == 0 || p.Name.Length == 0) continue;
                if (IsWhole(f[5]) && int.TryParse(f[5], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int h)) p.Happiness = Mood.Clamp(h);
                if (f[6] != "-")
                {
                    string[] xyz = f[6].Split(':');
                    if (xyz.Length == 3 && Coord(xyz[0], out double x) && Coord(xyz[1], out double y) && Coord(xyz[2], out double z))
                    {
                        p.HasStay = true;
                        p.Stay = new Vec3(x, y, z);
                    }
                }
                pets.Add(p);
            }
            return true;
        }

        /// <summary>Round half to even (72.5 → 72, 73.5 → 74). NaN gives 0.</summary>
        public static int RoundHalfEven(double v) => double.IsNaN(v) ? 0 : (int)Math.Round(v, MidpointRounding.ToEven);

        /// <summary>
        /// One decimal place, halves away from zero, computed as k = floor(|v| * 10 + 0.5) in doubles
        /// so every language prints the same text (1.25 → "1.3", -0.04 → "0.0").
        /// </summary>
        public static string F1(double v)
        {
            long k = (long)Math.Floor(Math.Abs(v) * 10.0 + 0.5);
            string sign = v < 0 && k != 0 ? "-" : string.Empty;
            return sign + (k / 10).ToString(CultureInfo.InvariantCulture) + "." + (k % 10).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A plain decimal number ([+-]digits[.digits][e[+-]digits]), finite and under 100000 in size.</summary>
        private static bool Coord(string s, out double v)
        {
            v = 0;
            return IsPlainNumber(s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && Vec3.Finite(v, 100000);
        }

        /// <summary>[+-] then ASCII digits only.</summary>
        internal static bool IsWhole(string s)
        {
            int i = s.Length > 0 && (s[0] == '+' || s[0] == '-') ? 1 : 0;
            if (i == s.Length) return false;
            for (; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        internal static bool IsPlainNumber(string s)
        {
            int i = 0, n = s?.Length ?? 0;
            if (i < n && (s[i] == '+' || s[i] == '-')) i++;
            int digits = 0;
            while (i < n && s[i] >= '0' && s[i] <= '9') { i++; digits++; }
            if (i < n && s[i] == '.')
            {
                i++;
                while (i < n && s[i] >= '0' && s[i] <= '9') { i++; digits++; }
            }
            if (digits == 0) return false;
            if (i < n && (s[i] == 'e' || s[i] == 'E'))
            {
                i++;
                if (i < n && (s[i] == '+' || s[i] == '-')) i++;
                int exp = 0;
                while (i < n && s[i] >= '0' && s[i] <= '9') { i++; exp++; }
                if (exp == 0) return false;
            }
            return i == n;
        }
    }
}
