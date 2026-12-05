using System;

namespace PetCore
{
    /// <summary>Mood and hunger settings (SPEC section 4). The defaults are the reference values.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class MoodRules
    {
        public static readonly MoodRules Default = new MoodRules();

        public double Start = 70;
        public double Max = 100;
        public double PetGain = 3;
        public int MaxPetsPerDay = 5;
        public double MealGain = 15;
        public double SnackGain = 4;
        public int MaxTreatsPerDay = 3;
        public double HungryDayLoss = 12;
        public int MaxCatchUpDays = 7;
        public double SadBelow = 30;
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum FeedResult { Fed, Full, NoTreats }

    /// <summary>
    /// Happiness 0..Max. Pats and treats raise it; a day that ends without a treat lowers it. Days
    /// are whole in-game days (any integer clock the game keeps); -1 means "never".
    /// </summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Mood
    {
        public static double Clamp(double h, MoodRules r = null)
        {
            r = r ?? MoodRules.Default;
            return double.IsNaN(h) ? r.Start : h < 0 ? 0 : h > r.Max ? r.Max : h;
        }

        public static bool Hungry(PetRecord p, int today) => p.FedDay != today;

        public static bool Sad(double happiness, MoodRules r = null) => happiness < (r ?? MoodRules.Default).SadBelow;

        /// <summary>
        /// Applies the days between state.LastDay and today, at most MaxCatchUpDays of them: each pet
        /// adopted by that day and not fed on it loses HungryDayLoss. A first run, or a clock that went
        /// backwards, only records today. Returns the number of days applied.
        /// </summary>
        public static int AdvanceTo(PetState state, int today, MoodRules r = null)
        {
            r = r ?? MoodRules.Default;
            if (today < 0) return 0;
            if (state.LastDay < 0 || state.LastDay > today)
            {
                state.LastDay = today;
                return 0;
            }
            int days = Math.Min(today - state.LastDay, r.MaxCatchUpDays);
            for (int d = 0; d < days; d++)
            {
                int ended = today - days + d;
                foreach (PetRecord p in state.Pets)
                    if (p.FedDay != ended && p.AdoptedDay <= ended)
                        p.Happiness = Clamp(p.Happiness - r.HungryDayLoss, r);
            }
            state.LastDay = today;
            return days;
        }

        /// <summary>A pat. Returns the happiness gained: PetGain (capped at Max), or 0 once the day's MaxPetsPerDay are used.</summary>
        public static double Pet(PetRecord p, int today, MoodRules r = null)
        {
            r = r ?? MoodRules.Default;
            if (p.PetDay != today)
            {
                p.PetDay = today;
                p.PetsToday = 0;
            }
            p.PetsToday++;
            if (p.PetsToday > r.MaxPetsPerDay) return 0;
            double before = p.Happiness;
            p.Happiness = Clamp(p.Happiness + r.PetGain, r);
            return p.Happiness - before;
        }

        /// <summary>
        /// One treat from the bag: the first of the day is a meal (MealGain), later ones snacks
        /// (SnackGain), MaxTreatsPerDay at most. Full is checked before the bag. A bag of
        /// <see cref="PetState.UnlimitedTreats"/> never runs out and is not decremented.
        /// </summary>
        public static FeedResult Feed(PetState state, PetRecord p, int today, MoodRules r = null)
        {
            r = r ?? MoodRules.Default;
            if (p.TreatsDay != today)
            {
                p.TreatsDay = today;
                p.TreatsToday = 0;
            }
            if (p.TreatsToday >= r.MaxTreatsPerDay) return FeedResult.Full;
            if (state.Treats != PetState.UnlimitedTreats)
            {
                if (state.Treats <= 0) return FeedResult.NoTreats;
                state.Treats--;
            }
            p.TreatsToday++;
            bool meal = p.FedDay != today;
            p.FedDay = today;
            p.Happiness = Clamp(p.Happiness + (meal ? r.MealGain : r.SnackGain), r);
            return FeedResult.Fed;
        }

        public static bool WantsTreat(PetRecord p, int today, MoodRules r = null) =>
            p.TreatsDay != today || p.TreatsToday < (r ?? MoodRules.Default).MaxTreatsPerDay;
    }
}
