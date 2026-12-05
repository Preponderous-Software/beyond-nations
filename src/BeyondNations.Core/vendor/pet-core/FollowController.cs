// Source-linked consumers that never set some data fields would get CS0649; those fields are part of the API.
#pragma warning disable CS0649
using System;

namespace PetCore
{
    /// <summary>The body language a pet shows.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum Pose { Stand, Sit, Lie, Walk, Run }

    /// <summary>What the pet's body does this tick.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum Act
    {
        /// <summary>Stop and show the pose.</summary>
        Hold,
        /// <summary>Walk or run to the target at the speed.</summary>
        Move,
        /// <summary>Appear at (the walkable point nearest) the target.</summary>
        Teleport,
    }

    /// <summary>Follow-controller settings (SPEC section 6). Distances in metres, times in seconds, speeds in m/s.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class FollowRules
    {
        public static readonly FollowRules Default = new FollowRules();

        public double TeleportDistance = 45;
        public double BrokenPathSeconds = 3;
        public double CatchUpDistance = 12;
        public double RejoinDistance = 15;
        public double StartSlack = 1.2;
        public double StopSlack = 0.2;
        public double SitAfter = 2.5;
        public double LieAfter = 14;
        public double StillSpeed = 0.3;
        public double RunGap = 6;
        public double OwnerRunSpeed = 3.2;
        public double WalkSpeed = 1.8;
        public double RunSpeed = 5.5;
        public double MaxSpeed = 9;
        public double RunSpeedFactor = 1.15;
        public double MinFollowDistance = 0.5;
        public double BrokenPathFollowFactor = 2.5;
        public double WanderSpeed = 1.1;
        public double WanderRadius = 5;
        public double RoamRadius = 12;
        public double HomeTeleportDistance = 30;
        public double StayReturnDistance = 1.5;
        public double StayTeleportDistance = 40;
        public double StayRunDistance = 5;
        public double StayLieAfter = 20;
        public double Arrived = 0.8;
        public double IdleMin = 4, IdleSpread = 8;
        public double NapChanceDay = 0.3, NapChanceNight = 0.7;
        public double NapMin = 30, NapSpread = 40;
    }

    /// <summary>What the game knows about the pet and its owner this tick.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    struct FollowInput
    {
        public PetMode Mode;
        public Vec3 Pet;
        public Vec3 Owner;
        /// <summary>Where the owner faces, on the ground plane (any length).</summary>
        public Vec3 OwnerForward;
        public double OwnerSpeed;
        public bool OwnerInVehicle;
        public bool HasHome;
        public Vec3 Home;
        public bool HasStay;
        public Vec3 Stay;
        public double FollowDistance;
        /// <summary>Following pets go home when the owner drives off (needs a home).</summary>
        public bool HomeWhenAway;
        /// <summary>The path to the current target is partial or invalid (water, a locked area).</summary>
        public bool PathBroken;
        public bool Night;
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    struct FollowDecision
    {
        public Act Act;
        public Pose Pose;
        public Vec3 Target;
        public double Speed;
        /// <summary>A stable reason code (SPEC section 6.6), for logs and tests.</summary>
        public string Reason;

        public override string ToString() => $"{Act} {Pose} {Target} @{Speed:0.#} ({Reason})";
    }

    /// <summary>
    /// The pet's brain: from where it and its owner are, decide to hold a pose, move or teleport.
    /// One per pet, ticked by the game; it remembers how long the owner has stood still, where it is
    /// wandering to and when a nap ends. Pure: no engine, no clock of its own, a seeded
    /// <see cref="PetRandom"/> for wandering.
    /// </summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class FollowController
    {
        private readonly FollowRules _r;
        private readonly PetRandom _rng;
        private double _clock;
        private double _ownerStill;
        private double _pathBrokenFor;
        private bool _moving;
        private bool _ownerWasDriving;
        private bool _awayAtHome;
        private bool _hasWander;
        private Vec3 _wanderTarget;
        private double _idleUntil;
        private double _napUntil;
        private double _heldFor;
        private bool _hasRoamAnchor;
        private Vec3 _roamAnchor;

        public FollowController(int seed, FollowRules rules = null)
        {
            _rng = new PetRandom(seed);
            _r = rules ?? FollowRules.Default;
        }

        /// <summary>The pet went home because its owner drove off.</summary>
        public bool AwayAtHome => _awayAtHome;

        /// <summary>"Follow me": a pet waiting at home comes back; wander and nap plans are dropped.</summary>
        public void Recall()
        {
            _awayAtHome = false;
            _ownerWasDriving = false;
            _hasWander = false;
            _napUntil = 0;
        }

        public FollowDecision Tick(FollowInput i, double dt)
        {
            if (dt < 0 || double.IsNaN(dt)) dt = 0;
            _clock += dt;
            _ownerStill = i.OwnerSpeed < _r.StillSpeed ? _ownerStill + dt : 0;
            _pathBrokenFor = i.PathBroken ? _pathBrokenFor + dt : 0;

            PetMode mode = PetModes.Effective(i.Mode, i.HasHome);
            if (mode != PetMode.Wander) _hasRoamAnchor = false;
            if (mode != PetMode.Follow)
            {
                _awayAtHome = false;
                _ownerWasDriving = false;
                switch (mode)
                {
                    case PetMode.Home: return AtHome(i);
                    case PetMode.Wander: return Roaming(i);
                    default: return Staying(i, dt);
                }
            }

            if (i.OwnerInVehicle)
            {
                _ownerWasDriving = true;
                _moving = false;
                if (i.HomeWhenAway && i.HasHome) _awayAtHome = true;
                else return Hold(Pose.Sit, i.Pet, "owner_in_vehicle");
            }
            else if (_ownerWasDriving)
            {
                _ownerWasDriving = false;
                if (!_awayAtHome && Vec3.FlatDistance(i.Pet, i.Owner) > _r.CatchUpDistance)
                    return Teleport(BehindOf(i, _r), "owner_left_vehicle");
            }

            if (_awayAtHome)
            {
                if (!i.OwnerInVehicle && Vec3.FlatDistance(i.Owner, i.Pet) < _r.RejoinDistance) _awayAtHome = false;
                else return AtHome(i);
            }
            return Following(i);
        }

        private FollowDecision Following(FollowInput i)
        {
            double follow = Math.Max(_r.MinFollowDistance, i.FollowDistance);
            double flat = Vec3.FlatDistance(i.Pet, i.Owner);
            double full = Vec3.Distance(i.Pet, i.Owner);
            if (full > _r.TeleportDistance)
                return Teleport(BehindOf(i, _r), "too_far");
            if (_pathBrokenFor > _r.BrokenPathSeconds && flat > follow * _r.BrokenPathFollowFactor)
                return Teleport(BehindOf(i, _r), "no_path");

            if (!_moving && flat > follow + _r.StartSlack) _moving = true;
            if (_moving && flat <= follow + _r.StopSlack) _moving = false;
            if (_moving)
            {
                bool run = flat > follow + _r.RunGap || i.OwnerSpeed > _r.OwnerRunSpeed;
                double speed = run ? Math.Min(_r.MaxSpeed, Math.Max(_r.RunSpeed, i.OwnerSpeed * _r.RunSpeedFactor))
                                   : Math.Max(_r.WalkSpeed, Math.Min(i.OwnerSpeed, _r.OwnerRunSpeed));
                Vec3 side = (i.Pet - i.Owner).FlatNormalized();
                if (side.FlatLength < 0.5) side = Back(i);
                return new FollowDecision
                {
                    Act = Act.Move,
                    Pose = run ? Pose.Run : Pose.Walk,
                    Target = i.Owner + side * follow,
                    Speed = speed,
                    Reason = run ? "catching_up" : "following",
                };
            }
            Pose pose = _ownerStill > _r.LieAfter ? Pose.Lie : _ownerStill > _r.SitAfter ? Pose.Sit : Pose.Stand;
            return Hold(pose, i.Pet, "by_owner");
        }

        private FollowDecision Staying(FollowInput i, double dt)
        {
            Vec3 spot = i.HasStay ? i.Stay : i.Pet;
            double d = Vec3.FlatDistance(i.Pet, spot);
            if (d > _r.StayTeleportDistance || (_pathBrokenFor > _r.BrokenPathSeconds && d > _r.StayReturnDistance * 2))
            {
                _heldFor = 0;
                return Teleport(spot, "stay_teleport");
            }
            if (d > _r.StayReturnDistance)
            {
                _heldFor = 0;
                bool run = d > _r.StayRunDistance;
                return new FollowDecision
                {
                    Act = Act.Move,
                    Pose = run ? Pose.Run : Pose.Walk,
                    Target = spot,
                    Speed = run ? _r.RunSpeed : _r.WalkSpeed,
                    Reason = run ? "stay_run" : "stay_walk",
                };
            }
            _heldFor += dt;
            return Hold(_heldFor > _r.StayLieAfter ? Pose.Lie : Pose.Sit, i.Pet, "staying");
        }

        private FollowDecision AtHome(FollowInput i)
        {
            double fromHome = Vec3.FlatDistance(i.Pet, i.Home);
            if (fromHome > _r.HomeTeleportDistance || (_pathBrokenFor > _r.BrokenPathSeconds && fromHome > _r.WanderRadius * 2))
            {
                _hasWander = false;
                _napUntil = 0;
                return Teleport(i.Home, "home_teleport");
            }
            return Potter(i, i.Home, _r.WanderRadius);
        }

        private FollowDecision Roaming(FollowInput i)
        {
            if (!_hasRoamAnchor)
            {
                _hasRoamAnchor = true;
                _roamAnchor = i.Pet;
                _hasWander = false;
            }
            return Potter(i, _roamAnchor, _r.RoamRadius);
        }

        /// <summary>Walk to a random point within radius of the centre, rest, sometimes nap, repeat.</summary>
        private FollowDecision Potter(FollowInput i, Vec3 centre, double radius)
        {
            if (_clock < _napUntil) return Hold(Pose.Lie, i.Pet, "napping");
            if (_hasWander)
            {
                if (Vec3.FlatDistance(i.Pet, _wanderTarget) > _r.Arrived && _pathBrokenFor < _r.BrokenPathSeconds)
                    return Wander(_wanderTarget);
                _hasWander = false;
                _idleUntil = _clock + _r.IdleMin + _rng.NextDouble() * _r.IdleSpread;
                if (_rng.NextDouble() < (i.Night ? _r.NapChanceNight : _r.NapChanceDay))
                    _napUntil = _clock + _r.NapMin + _rng.NextDouble() * _r.NapSpread;
            }
            if (_clock < _idleUntil) return Hold(Pose.Sit, i.Pet, "resting");
            double a = _rng.NextDouble() * Math.PI * 2.0;
            double rr = 1 + _rng.NextDouble() * (radius - 1);
            _wanderTarget = centre + new Vec3(Math.Cos(a) * rr, 0, Math.Sin(a) * rr);
            _hasWander = true;
            return Wander(_wanderTarget);
        }

        private FollowDecision Wander(Vec3 to) =>
            new FollowDecision { Act = Act.Move, Pose = Pose.Walk, Target = to, Speed = _r.WanderSpeed, Reason = "wandering" };

        private static Vec3 Back(FollowInput i)
        {
            Vec3 fwd = i.OwnerForward.FlatNormalized();
            return fwd.FlatLength < 0.5 ? new Vec3(0, 0, -1) : fwd * -1;
        }

        /// <summary>A spot just behind the owner (follow distance + 0.5 m), where a pet can appear unseen.</summary>
        public static Vec3 BehindOf(FollowInput i, FollowRules r = null)
        {
            r = r ?? FollowRules.Default;
            return i.Owner + Back(i) * (Math.Max(r.MinFollowDistance, i.FollowDistance) + 0.5);
        }

        private static FollowDecision Hold(Pose pose, Vec3 at, string why) =>
            new FollowDecision { Act = Act.Hold, Pose = pose, Target = at, Speed = 0, Reason = why };

        private FollowDecision Teleport(Vec3 to, string why)
        {
            _moving = false;
            _pathBrokenFor = 0;
            return new FollowDecision { Act = Act.Teleport, Pose = Pose.Stand, Target = to, Speed = 0, Reason = why };
        }
    }
}
