// Source-linked consumers that never set some data fields would get CS0649; those fields are part of the API.
#pragma warning disable CS0649
using System;

namespace PetCore
{
    /// <summary>Why a tame attempt may or may not go ahead (SPEC section 5.1).</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum TameCheck { Ok, NotTameable, AlreadyPet, Disabled, AtLimit, MissingItems }

    /// <summary>What the game knows when a player tries to tame a creature.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    struct TameRequest
    {
        /// <summary>False for players and things that are not creatures.</summary>
        public bool Tameable;
        public bool AlreadyPet;
        /// <summary>Taming is switched on for this kind.</summary>
        public bool Enabled;
        public int PetCount;
        public int PetLimit;
        public int ItemsHeld;
        public int ItemsRequired;
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    struct TameOutcome
    {
        public bool Tamed;
        /// <summary>The taming items are used up whether or not it worked.</summary>
        public bool ItemsConsumed;
        /// <summary>The player's "taming" session ends (they must start a new one to try again).</summary>
        public bool EndSession;
    }

    /// <summary>Taming by chance: a gate, then one roll against the kind's chance.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Taming
    {
        /// <summary>The first failing check in the order NotTameable, AlreadyPet, Disabled, AtLimit, MissingItems.</summary>
        public static TameCheck Check(TameRequest q)
        {
            if (!q.Tameable) return TameCheck.NotTameable;
            if (q.AlreadyPet) return TameCheck.AlreadyPet;
            if (!q.Enabled) return TameCheck.Disabled;
            if (q.PetCount >= q.PetLimit) return TameCheck.AtLimit;
            if (q.ItemsHeld < q.ItemsRequired) return TameCheck.MissingItems;
            return TameCheck.Ok;
        }

        /// <summary>A refusal ends the session, except Disabled (the player may try another creature).</summary>
        public static bool EndsSession(TameCheck c) => c != TameCheck.Ok && c != TameCheck.Disabled;

        /// <summary>One roll: tamed when roll &lt; chance. Items are used either way.</summary>
        public static TameOutcome Attempt(double chance, double roll, bool cancelAfterFail)
        {
            bool ok = Odds.Succeeds(chance, roll);
            return new TameOutcome { Tamed = ok, ItemsConsumed = true, EndSession = ok || cancelAfterFail };
        }
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Odds
    {
        /// <summary>True when roll (in [0,1)) is below chance. Chance 1 always succeeds, 0 (or NaN) never.</summary>
        public static bool Succeeds(double chance, double roll) => !double.IsNaN(chance) && !double.IsNaN(roll) && roll < chance;
    }

    /// <summary>Befriending settings (SPEC section 5.2).</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class BondRules
    {
        public static readonly BondRules Default = new BondRules();

        public int FeedsNeeded = 3;
        /// <summary>A treat sooner than this after the last one is refused ("still eating").</summary>
        public double MinGapSeconds = 6;
        /// <summary>This long without a treat and the creature forgets you.</summary>
        public double ForgetSeconds = 600;
        /// <summary>Chance that an accepted treat counts toward the bond.</summary>
        public double ChancePerFeed = 1;
        /// <summary>How far it keeps from you at trust 0 and at trust 1.</summary>
        public double FarKeep = 4;
        public double NearKeep = 1.5;
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum BondResult { Ate, TooSoon, Refused, Befriended }

    /// <summary>
    /// Befriending by repeated feeding: each accepted treat (spaced at least MinGapSeconds) may
    /// count; FeedsNeeded counted treats make it yours. Times are seconds on any steady clock.
    /// </summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class Bond
    {
        private readonly BondRules _r;
        private bool _started;
        private double _last;

        public Bond(BondRules rules = null)
        {
            _r = rules ?? BondRules.Default;
        }

        public int Feeds { get; private set; }

        public BondResult Feed(double now, double roll = 0)
        {
            if (_started && now - _last > _r.ForgetSeconds)
            {
                Feeds = 0;
                _started = false;
            }
            if (_started && now - _last < _r.MinGapSeconds) return BondResult.TooSoon;
            _started = true;
            _last = now;
            if (!Odds.Succeeds(_r.ChancePerFeed, roll)) return BondResult.Refused;
            Feeds++;
            return Feeds >= _r.FeedsNeeded ? BondResult.Befriended : BondResult.Ate;
        }

        public bool Remembers(double now) => Feeds > 0 && now - _last <= _r.ForgetSeconds;

        /// <summary>0 (wary) to 1 (yours).</summary>
        public double Trust(double now) => Remembers(now) ? Math.Min(1.0, Feeds / (double)Math.Max(1, _r.FeedsNeeded)) : 0;

        /// <summary>How far it keeps from you: FarKeep at trust 0, NearKeep at trust 1, straight line between.</summary>
        public double KeepAway(double now) => _r.FarKeep - (_r.FarKeep - _r.NearKeep) * Trust(now);
    }
}
