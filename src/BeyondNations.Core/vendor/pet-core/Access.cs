// Source-linked consumers that never set some data fields would get CS0649; those fields are part of the API.
#pragma warning disable CS0649
using System.Collections.Generic;

namespace PetCore
{
    /// <summary>The command catalogue (SPEC section 7.3), grouped by who may use them.</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum PetCommand
    {
        // interact: anyone on an unlocked pet; owner and trusted on a locked one
        View, Pat, Feed, Mount,
        // order: the owner (and trusted players when the rules allow)
        Follow, Stay, Wander, Home, Call, Gather, Send, Recall,
        // manage: the owner only
        Rename, Lock, Unlock, Trust, Untrust, Transfer, Release,
    }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum CommandGroup { Interact, Order, Manage }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum AccessResult { Ok, NoAccess, NotOwner }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    enum TransferResult { Ok, NotOwner, SameOwner, RecipientAtLimit }

#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    sealed class AccessRules
    {
        public static readonly AccessRules Default = new AccessRules();

        /// <summary>Trusted players may give orders (follow, stay, ...), not only interact.</summary>
        public bool TrustedCanOrder;
    }

    /// <summary>Ownership, locking and trusted players (SPEC section 9).</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Access
    {
        public static CommandGroup GroupOf(PetCommand c)
        {
            if (c <= PetCommand.Mount) return CommandGroup.Interact;
            if (c <= PetCommand.Recall) return CommandGroup.Order;
            return CommandGroup.Manage;
        }

        public static bool IsOwner(PetRecord p, string player) => !string.IsNullOrEmpty(player) && p.Owner == player;

        public static bool IsTrusted(PetRecord p, string player) => !string.IsNullOrEmpty(player) && p.Trusted.Contains(player);

        /// <summary>Interact: unlocked pets are open to everyone; locked ones to the owner and trusted players.</summary>
        public static bool CanInteract(PetRecord p, string player) =>
            !p.Locked || IsOwner(p, player) || IsTrusted(p, player);

        public static AccessResult Authorize(PetCommand c, PetRecord p, string player, AccessRules r = null)
        {
            r = r ?? AccessRules.Default;
            switch (GroupOf(c))
            {
                case CommandGroup.Interact:
                    return CanInteract(p, player) ? AccessResult.Ok : AccessResult.NoAccess;
                case CommandGroup.Order:
                    if (IsOwner(p, player)) return AccessResult.Ok;
                    return r.TrustedCanOrder && IsTrusted(p, player) ? AccessResult.Ok : AccessResult.NotOwner;
                default:
                    return IsOwner(p, player) ? AccessResult.Ok : AccessResult.NotOwner;
            }
        }

        /// <summary>Adds a trusted player. False (no change) for the owner, an empty id or one already trusted.</summary>
        public static bool Grant(PetRecord p, string player)
        {
            player = Ids.Safe(player);
            if (player.Length == 0 || player == p.Owner || p.Trusted.Contains(player)) return false;
            p.Trusted.Add(player);
            return true;
        }

        public static bool Revoke(PetRecord p, string player) => p.Trusted.Remove(player ?? string.Empty);

        /// <summary>
        /// Gives the pet to another player. Only the owner may, never to themselves, and not when the
        /// recipient already has their limit of pets. On Ok the recipient leaves the trusted list
        /// (they now own it) and the old owner is not added to it.
        /// </summary>
        public static TransferResult Transfer(PetRecord p, string from, string to, int recipientCount, int recipientLimit)
        {
            if (!IsOwner(p, from)) return TransferResult.NotOwner;
            to = Ids.Safe(to);
            if (to.Length == 0 || to == from) return TransferResult.SameOwner;
            if (recipientCount >= recipientLimit) return TransferResult.RecipientAtLimit;
            p.Owner = to;
            p.Trusted.Remove(to);
            return TransferResult.Ok;
        }
    }

    /// <summary>Mode changes as commands (SPEC section 3.3).</summary>
#if PETCORE_PUBLIC
    public
#else
    internal
#endif
    static class Orders
    {
        /// <summary>
        /// Sets the pet's mode. Stay records the spot (the pet's position, or a sent-to spot); any
        /// other mode clears it. Home needs a home: without one the order is refused (false).
        /// </summary>
        public static bool SetMode(PetRecord p, PetMode mode, Vec3 spot)
        {
            if (mode == PetMode.Home && !p.HasHome) return false;
            p.Mode = mode;
            p.HasStay = mode == PetMode.Stay;
            p.Stay = mode == PetMode.Stay ? spot : Vec3.Zero;
            return true;
        }

        /// <summary>A "send": the pet goes to the spot and stays there (Stay mode at that spot; no new field).</summary>
        public static void SendTo(PetRecord p, Vec3 spot) => SetMode(p, PetMode.Stay, spot);

        /// <summary>The pets that Gather or "all follow" applies to: every pet the owner has, in roster order.</summary>
        public static List<string> OwnedBy(IList<PetRecord> pets, string owner)
        {
            var ids = new List<string>();
            foreach (PetRecord p in pets)
                if (p.Owner == owner) ids.Add(p.Id);
            return ids;
        }
    }
}
