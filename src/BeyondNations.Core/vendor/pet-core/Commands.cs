// Source-linked consumers that never set some data fields would get CS0649; those fields are part of the API.
#pragma warning disable CS0649
using System;
using System.Collections.Generic;

namespace PetCore
{
    /// <summary>What a press of the interact key on a pet came to (SPEC section 7.1).</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum PressResult { None, Pending, Tap, Hold }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class PressRules
    {
        public static readonly PressRules Default = new PressRules();

        public double HoldSeconds = 0.5;
        /// <summary>The fill ring shows only after this long, so a quick tap never flashes it.</summary>
        public double FillDelay = 0.12;
        /// <summary>Looking away from the pet this long while holding cancels the press.</summary>
        public double LookAwaySeconds = 0.25;
    }

    /// <summary>
    /// Tap or hold on the interact key while looking at a pet: started by the pet's interact
    /// event, then ticked with the clock, whether the key is down and whether the player still looks
    /// at that pet. A short look-away is forgiven; a longer one swallows the press.
    /// </summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class HoldPress
    {
        private readonly PressRules _r;
        private string _id;
        private double _since, _last, _away;
        private bool _used;

        public HoldPress(PressRules rules = null)
        {
            _r = rules ?? PressRules.Default;
        }

        public string Id => _id;

        public bool Active => _id != null;

        public void Start(string id, double now)
        {
            _id = id;
            _since = now;
            _last = now;
            _away = 0;
            _used = false;
        }

        public void Cancel() => _id = null;

        public PressResult Tick(double now, bool keyDown, bool onPet)
        {
            if (_id == null) return PressResult.None;
            double dt = Math.Max(0, now - _last);
            _last = now;
            if (_used)
            {
                if (!keyDown) _id = null;
                return PressResult.None;
            }
            _away = onPet ? 0 : _away + dt;
            if (_away > _r.LookAwaySeconds)
            {
                _used = true;
                if (!keyDown) _id = null;
                return PressResult.None;
            }
            double held = now - _since;
            if (!keyDown)
            {
                _id = null;
                return held < _r.HoldSeconds ? PressResult.Tap : PressResult.None;
            }
            if (held >= _r.HoldSeconds)
            {
                _used = true;
                return PressResult.Hold;
            }
            return PressResult.Pending;
        }

        /// <summary>0..1 for a radial fill while a hold builds, else 0.</summary>
        public double Fill(double now)
        {
            if (_id == null || _used) return 0;
            double t = (now - _since - _r.FillDelay) / (_r.HoldSeconds - _r.FillDelay);
            return t <= 0 ? 0 : t >= 1 ? 1 : t;
        }
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum SendCheck { Ok, NoSpot, TooFar, NotGround, NoPath }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    struct SendCandidate
    {
        public string Id;
        public PetMode Mode;
        /// <summary>Metres from the player.</summary>
        public double Distance;
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class SendRules
    {
        public static readonly SendRules Default = new SendRules();

        public double Range = 30;
        /// <summary>The hit surface's normal needs at least this much "up" (about 53 degrees of slope).</summary>
        public double GroundNormalY = 0.6;
        public double NavSlack = 1.2;
        public double NavSlackY = 1.5;
        public double LookRadius = 0.6;
        /// <summary>The look cone widens by this many metres per metre of distance.</summary>
        public double LookWiden = 0.01;
        /// <summary>Two pets this close to the ray count as a tie; the nearer one wins.</summary>
        public double LookTie = 0.15;
        public double SpreadRadius = 0.9;
    }

    /// <summary>"Send to spot" and "look at a pet" (SPEC section 7.2).</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Send
    {
        /// <summary>
        /// Checks an aimed spot: the look ray from <paramref name="from"/> hit something at
        /// <paramref name="hitPoint"/> (surface normal up part <paramref name="normalY"/>) and a walkable
        /// point <paramref name="navPoint"/> was (or was not) found near it. On Ok the target is the walkable point.
        /// </summary>
        public static SendCheck Validate(Vec3 from, bool hit, Vec3 hitPoint, double normalY, bool sampled, Vec3 navPoint, out Vec3 target, SendRules r = null)
        {
            r = r ?? SendRules.Default;
            target = hitPoint;
            if (!hit || double.IsNaN(hitPoint.X) || double.IsNaN(hitPoint.Y) || double.IsNaN(hitPoint.Z)) return SendCheck.NoSpot;
            if (Vec3.Distance(from, hitPoint) > r.Range) return SendCheck.TooFar;
            if (!(normalY >= r.GroundNormalY)) return SendCheck.NotGround;
            if (!sampled || Vec3.FlatDistance(hitPoint, navPoint) > r.NavSlack || Math.Abs(hitPoint.Y - navPoint.Y) > r.NavSlackY)
                return SendCheck.NoPath;
            target = navPoint;
            return SendCheck.Ok;
        }

        /// <summary>
        /// Which pets a send goes to: the nearest following one, or with <paramref name="all"/> every
        /// following one, nearest first (ties keep input order). Other modes are left alone.
        /// </summary>
        public static List<string> Pick(IList<SendCandidate> pets, bool all)
        {
            var following = new List<SendCandidate>();
            foreach (SendCandidate c in pets)
                if (c.Mode == PetMode.Follow && !string.IsNullOrEmpty(c.Id) && !double.IsNaN(c.Distance)) following.Add(c);
            // insertion sort: stable, so equal distances keep their order in every language
            for (int i = 1; i < following.Count; i++)
            {
                SendCandidate x = following[i];
                int j = i - 1;
                while (j >= 0 && following[j].Distance > x.Distance)
                {
                    following[j + 1] = following[j];
                    j--;
                }
                following[j + 1] = x;
            }
            var ids = new List<string>();
            foreach (SendCandidate c in following)
            {
                ids.Add(c.Id);
                if (!all) break;
            }
            return ids;
        }

        /// <summary>Where pet index of count sent together waits: the spot, or evenly round it at SpreadRadius.</summary>
        public static Vec3 Spread(Vec3 spot, int index, int count, SendRules r = null)
        {
            r = r ?? SendRules.Default;
            if (count <= 1 || index < 0) return spot;
            double a = Math.PI * 2.0 * index / count;
            return spot + new Vec3(Math.Cos(a) * r.SpreadRadius, 0, Math.Sin(a) * r.SpreadRadius);
        }

        /// <summary>
        /// The pet the player looks at: nearest the look ray, in front, within Range, inside a cone of
        /// LookRadius + distance * LookWiden; on a near-tie the nearer pet. -1 for none.
        /// </summary>
        public static int LookedAt(Vec3 eye, Vec3 forward, IList<Vec3> points, SendRules r = null)
        {
            r = r ?? SendRules.Default;
            double fl = forward.Length;
            if (fl < 1e-5) return -1;
            Vec3 f = forward * (1.0 / fl);
            int best = -1;
            double bestOff = double.MaxValue, bestAlong = double.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                Vec3 to = points[i] - eye;
                double along = to.X * f.X + to.Y * f.Y + to.Z * f.Z;
                if (along <= 0 || along > r.Range) continue;
                double off = (to - f * along).Length;
                if (off > r.LookRadius + along * r.LookWiden) continue;
                if (off < bestOff - r.LookTie || (Math.Abs(off - bestOff) <= r.LookTie && along < bestAlong))
                {
                    best = i;
                    bestOff = off;
                    bestAlong = along;
                }
            }
            return best;
        }
    }
}
