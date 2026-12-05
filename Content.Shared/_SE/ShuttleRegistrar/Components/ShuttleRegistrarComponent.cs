using Content.Shared.Access;
using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._SE.ShuttleRegistrar.Components;

[RegisterComponent]
public sealed partial class ShuttleRegistrarComponent : Component
{
    [DataField]
    public float Range = 128f; // Meters

    [DataField("idContainer")]
    public string IdContainerId = "id_container";

    [DataField]
    public List<ProtoId<AccessLevelPrototype>> NewAccessLevels = [];

    [DataField]
    public int MaxShuttleNameLength = 30;

    [DataField]
    public ProtoId<JobPrototype> RecordJob = "Captain";

    [DataField]
    public SoundSpecifier ConfirmSound = new SoundPathSpecifier("/Audio/Effects/Cargo/ping.ogg");

    [DataField]
    public SoundSpecifier ErrorSound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");
}
