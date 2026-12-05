using System;
using System.Collections.Generic;

namespace PetCore
{
    /// <summary>A save that pet-core will not load. <see cref="Code"/> is one of SPEC section 12.4's error codes.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class SaveFormatException : FormatException
    {
        public readonly string Code;

        public SaveFormatException(string code, string message) : base(message)
        {
            Code = code;
        }
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class LoadOptions
    {
        public static readonly LoadOptions Default = new LoadOptions();

        /// <summary>Pets past this many are dropped, so a hand-edited file cannot spawn a crowd.</summary>
        public int MaxPets = 64;
        public PetMode ModeFallback = PetMode.Follow;
        public MoodRules Mood = MoodRules.Default;
        public NameRules Names = NameRules.Default;
    }

    /// <summary>
    /// The versioned save file (SPEC section 12). Readers reject files that are not pet-core saves
    /// or that come from a newer version, clamp out-of-range values and skip bad pets. Writers always
    /// write the current version.
    /// </summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class SaveFormat
    {
        public const string FormatName = "pet-core";

        public static string Write(PetState s)
        {
            var root = new Dictionary<string, object>
            {
                ["format"] = FormatName,
                ["version"] = PetState.CurrentVersion,
                ["treats"] = s.Treats,
                ["lastDay"] = s.LastDay,
            };
            var pets = new List<object>();
            foreach (PetRecord p in s.Pets)
            {
                var d = new Dictionary<string, object>
                {
                    ["id"] = p.Id,
                    ["owner"] = p.Owner ?? string.Empty,
                    ["name"] = p.Name,
                    ["kind"] = p.Kind ?? string.Empty,
                    ["mode"] = PetModes.Name(p.Mode),
                    ["happiness"] = p.Happiness,
                    ["home"] = p.Home ?? string.Empty,
                };
                if (p.HasStay) d["stay"] = new List<object> { p.Stay.X, p.Stay.Y, p.Stay.Z };
                d["fedDay"] = p.FedDay;
                d["treatsDay"] = p.TreatsDay;
                d["treatsToday"] = p.TreatsToday;
                d["petDay"] = p.PetDay;
                d["petsToday"] = p.PetsToday;
                d["adoptedDay"] = p.AdoptedDay;
                d["locked"] = p.Locked;
                var trusted = new List<object>();
                foreach (string t in p.Trusted) trusted.Add(t);
                d["trusted"] = trusted;
                var extra = new Dictionary<string, object>();
                foreach (KeyValuePair<string, string> kv in p.Extra) extra[kv.Key] = kv.Value;
                d["extra"] = extra;
                pets.Add(d);
            }
            root["pets"] = pets;
            return PetJson.Write(root);
        }

        public static PetState Read(string json, LoadOptions o = null)
        {
            o = o ?? LoadOptions.Default;
            object parsed;
            try
            {
                parsed = PetJson.Parse(json);
            }
            catch (FormatException e)
            {
                throw new SaveFormatException("not_json", e.Message);
            }
            if (!(parsed is Dictionary<string, object> root)) throw new SaveFormatException("not_object", "save is not a JSON object");
            object format = PetJson.Get(root, "format");
            if (format != null && !(format is string fs && fs == FormatName))
                throw new SaveFormatException("wrong_format", "save is not a pet-core save");
            int version = PetJson.Int(root, "version", -1);
            if (version < 1) throw new SaveFormatException("no_version", "save has no version");
            if (version > PetState.CurrentVersion)
                throw new SaveFormatException("too_new", $"save is version {version}, newer than this library ({PetState.CurrentVersion})");

            var s = new PetState
            {
                Treats = Clamp(PetJson.Int(root, "treats", 0), PetState.UnlimitedTreats, PetState.MaxTreats),
                LastDay = Math.Max(-1, PetJson.Int(root, "lastDay", -1)),
            };
            if (!(PetJson.Get(root, "pets") is List<object> pets)) return s;
            foreach (object item in pets)
            {
                if (s.Pets.Count >= o.MaxPets) break;
                if (!(item is Dictionary<string, object> d)) continue;
                var p = new PetRecord
                {
                    Id = Ids.Safe(PetJson.Str(d, "id", string.Empty)),
                    Owner = Ids.Safe(PetJson.Str(d, "owner", string.Empty)),
                    Name = Naming.Clean(PetJson.Str(d, "name", string.Empty), o.Names),
                    Kind = Ids.Field(PetJson.Str(d, "kind", string.Empty)),
                    Mode = PetModes.Parse(PetJson.Str(d, "mode", string.Empty), o.ModeFallback),
                    Happiness = Mood.Clamp(PetJson.Num(d, "happiness", o.Mood.Start), o.Mood),
                    Home = Ids.Safe(PetJson.Str(d, "home", string.Empty)),
                    FedDay = Math.Max(-1, PetJson.Int(d, "fedDay", -1)),
                    TreatsDay = Math.Max(-1, PetJson.Int(d, "treatsDay", -1)),
                    TreatsToday = Clamp(PetJson.Int(d, "treatsToday", 0), 0, o.Mood.MaxTreatsPerDay),
                    PetDay = Math.Max(-1, PetJson.Int(d, "petDay", -1)),
                    PetsToday = Clamp(PetJson.Int(d, "petsToday", 0), 0, 1000),
                    AdoptedDay = Math.Max(0, PetJson.Int(d, "adoptedDay", 0)),
                    Locked = PetJson.Bool(d, "locked", false),
                };
                if (p.Id.Length == 0 || p.Name.Length == 0 || s.Get(p.Id) != null) continue;
                if (PetJson.Get(d, "stay") is List<object> stay && stay.Count == 3
                    && stay[0] is double x && stay[1] is double y && stay[2] is double z)
                {
                    var v = new Vec3(x, y, z);
                    if (v.IsFinite(100000))
                    {
                        p.HasStay = true;
                        p.Stay = v;
                    }
                }
                if (PetJson.Get(d, "trusted") is List<object> trusted)
                    foreach (object t in trusted)
                    {
                        if (!(t is string ts)) continue;
                        string id = Ids.Safe(ts);
                        if (id.Length > 0 && id != p.Owner && !p.Trusted.Contains(id)) p.Trusted.Add(id);
                    }
                if (PetJson.Get(d, "extra") is Dictionary<string, object> extra)
                    foreach (KeyValuePair<string, object> kv in extra)
                        if (kv.Value is string es) p.Extra[kv.Key] = es;
                s.Pets.Add(p);
            }
            return s;
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
