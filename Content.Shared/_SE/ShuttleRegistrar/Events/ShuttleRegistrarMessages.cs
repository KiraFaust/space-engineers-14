using Robust.Shared.Serialization;

namespace Content.Shared._SE.ShuttleRegistrar.Events;

[Serializable, NetSerializable]
public sealed class ShuttleRegistrarGridClaimMessage(NetEntity grid, string name) : BoundUserInterfaceMessage
{
    public readonly NetEntity Grid = grid;
    public readonly string Name = name;
}
