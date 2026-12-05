using System;
using System.Collections.Generic;

namespace PetCore
{
    /// <summary>One pet (SPEC section 2). Plain data; the rules live in the static classes.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class PetRecord
    {
        public string Id = string.Empty;
        /// <summary>The owning player's id, or empty when the game keeps one roster per player.</summary>
        public string Owner = string.Empty;
        public string Name = string.Empty;
        /// <summary>Game-defined species / look key (e.g. "dog.mutt.tan", "wolf").</summary>
        public string Kind = string.Empty;
        public PetMode Mode = PetMode.Follow;
        public double Happiness = MoodRules.Default.Start;
        /// <summary>Game-defined home id (a property code, a bed's id), or empty.</summary>
        public string Home = string.Empty;
        public bool HasStay;
        public Vec3 Stay;
        public int FedDay = -1;
        public int TreatsDay = -1;
        public int TreatsToday;
        public int PetDay = -1;
        public int PetsToday;
        public int AdoptedDay;
        public bool Locked;
        /// <summary>Players other than the owner who may use the pet when it is locked.</summary>
        public List<string> Trusted = new List<string>();
        /// <summary>Game-specific fields pet-core carries but never reads (string to string).</summary>
        public Dictionary<string, string> Extra = new Dictionary<string, string>();

        public bool HasHome => !string.IsNullOrEmpty(Home);

        public PetRecord Clone()
        {
            var c = (PetRecord)MemberwiseClone();
            c.Trusted = new List<string>(Trusted);
            c.Extra = new Dictionary<string, string>(Extra);
            return c;
        }
    }

    /// <summary>A save's worth of pets plus the shared treat bag and the last day mood was advanced to.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class PetState
    {
        public const int CurrentVersion = 1;
        public const int MaxTreats = 999;
        /// <summary>A treat count of -1 means the game has no treat bag: feeding never runs out.</summary>
        public const int UnlimitedTreats = -1;

        public int Treats;
        public int LastDay = -1;
        public readonly List<PetRecord> Pets = new List<PetRecord>();

        public PetRecord Get(string id)
        {
            foreach (PetRecord p in Pets)
                if (p.Id == id) return p;
            return null;
        }

        public List<string> Names(string owner = null)
        {
            var names = new List<string>();
            foreach (PetRecord p in Pets)
                if (owner == null || p.Owner == owner) names.Add(p.Name);
            return names;
        }

        public int CountOwnedBy(string owner)
        {
            int n = 0;
            foreach (PetRecord p in Pets)
                if (p.Owner == owner) n++;
            return n;
        }

        public bool IsEmpty => Pets.Count == 0 && Treats == 0;
    }
}
