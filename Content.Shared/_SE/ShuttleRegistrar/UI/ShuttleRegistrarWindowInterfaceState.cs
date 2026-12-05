using Content.Shared.Shuttles.BUIStates;
using Robust.Shared.Serialization;

namespace Content.Shared._SE.ShuttleRegistrar.UI;

[Serializable, NetSerializable]
public sealed class ShuttleRegistrarWindowInterfaceState(
    HashSet<NetEntity> grids,
    NavInterfaceState navState,
    bool idPresent,
    bool canClaim,
    string? deedShuttleName
) : BoundUserInterfaceState
{
    public readonly HashSet<NetEntity> Grids = grids;
    public readonly NavInterfaceState NavState = navState;
    public readonly bool IdPresent = idPresent;
    public readonly bool CanClaim = canClaim;
    public readonly string? DeedShuttleName = deedShuttleName;
}
