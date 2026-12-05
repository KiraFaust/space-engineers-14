using Content.Shared._SE.ShuttleRegistrar.Events;
using Content.Shared._SE.ShuttleRegistrar.UI;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._SE.ShuttleRegistrar.UI;

[UsedImplicitly]
public sealed class ShuttleRegistrarWindowBoundUserInterface(EntityUid owner, Enum uiKey)
    : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private ShuttleRegistrarWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ShuttleRegistrarWindow>();

        _window.OnGridClaim += OnGridClaim;
    }

    private void OnGridClaim(NetEntity grid, string name)
    {
        SendMessage(new ShuttleRegistrarGridClaimMessage(grid, name));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (_window == null || state is not ShuttleRegistrarWindowInterfaceState registrarState)
            return;

        _window.UpdateState(registrarState);
    }
}
