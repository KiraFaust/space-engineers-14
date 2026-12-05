using System.Diagnostics.CodeAnalysis;
using Content.Server.Access.Systems;
using Content.Server.Maps.NameGenerators;
using Content.Server.Popups;
using Content.Server.Power.Components;
using Content.Server.Preferences.Managers;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Systems;
using Content.Shared._SE.ShuttleRegistrar.Components;
using Content.Shared._SE.ShuttleRegistrar.Events;
using Content.Shared._SE.ShuttleRegistrar.UI;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Forensics.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Station;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Systems;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._SE.ShuttleRegistrar.Systems;

public sealed partial class ShuttleRegistrarSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private AccessSystem _access = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private UserInterfaceSystem _userInterface = default!;
    [Dependency] private IServerPreferencesManager _preferences = default!;

    private static readonly NanotrasenNameGenerator NameGenerator = new();

    private static readonly StationConfig StationConfig = new()
    {
        StationPrototype = "StandardNanotrasenStation",
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ShuttleRegistrarComponent, EntInsertedIntoContainerMessage>(OnContainerModified);
        SubscribeLocalEvent<ShuttleRegistrarComponent, EntRemovedFromContainerMessage>(OnContainerModified);

        Subs.BuiEvents<ShuttleRegistrarComponent>(ShuttleRegistrarUiKey.Key,
            subs =>
            {
                subs.Event<BoundUIOpenedEvent>(OnUIOpened);
                subs.Event<ShuttleRegistrarGridClaimMessage>(OnGridClaim);
            }
        );
    }

    private void OnContainerModified(
        EntityUid registrar,
        ShuttleRegistrarComponent registrarComp,
        ContainerModifiedMessage args
    )
    {
        if (args.Container.ID != registrarComp.IdContainerId)
            return;

        UpdateUserInterface(registrar, registrarComp);
    }

    private void OnUIOpened(EntityUid registrar, ShuttleRegistrarComponent registrarComp, BoundUIOpenedEvent args)
    {
        UpdateUserInterface(registrar, registrarComp);
    }

    private void OnGridClaim(
        EntityUid registrar,
        ShuttleRegistrarComponent registrarComp,
        ShuttleRegistrarGridClaimMessage args
    )
    {
        if (args.Actor is not { Valid: true } user)
            return;

        if (!CanClaim(registrar, registrarComp, out var idCard, out var idShuttleName))
        {
            _audio.PlayPvs(registrarComp.ErrorSound, registrar);

            if (idCard == null)
                _popup.PopupEntity(Loc.GetString("shuttle-registrar-no-id"), registrar, user);
            else
            {
                _popup.PopupEntity(
                    Loc.GetString(
                        "shuttle-registrar-id-already-deeded",
                        ("shuttleName", idShuttleName ?? Loc.GetString("shuttle-registrar-unknown-shuttle"))
                    ),
                    registrar,
                    user
                );
            }

            UpdateUserInterface(registrar, registrarComp);
            return;
        }

        var name = args.Name.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            _audio.PlayPvs(registrarComp.ErrorSound, registrar);
            _popup.PopupEntity(Loc.GetString("shuttle-registrar-invalid-name"), registrar, user);
            return;
        }

        if (name.Length > registrarComp.MaxShuttleNameLength)
        {
            _audio.PlayPvs(registrarComp.ErrorSound, registrar);
            _popup.PopupEntity(Loc.GetString("shuttle-registrar-too-long-name"), registrar, user);
            return;
        }

        var shuttleName = NameGenerator.FormatName($"{name} {{1}}");

        if (!TryGetEntity(args.Grid, out var gridUid)
            || gridUid.Value is not { Valid: true } grid
            || !GridClaimable(registrar, registrarComp, grid))
        {
            _audio.PlayPvs(registrarComp.ErrorSound, registrar);
            _popup.PopupEntity(Loc.GetString("shuttle-registrar-not-claimable-grid"), registrar, user);
            UpdateUserInterface(registrar, registrarComp);
            return;
        }

        var station = _station.InitializeNewStation(StationConfig, [grid], shuttleName);
        var recordsComp = EnsureComp<StationRecordsComponent>(station);

        var holderComp = EnsureComp<ShuttleDeedHolderComponent>(idCard.Value);
        holderComp.Shuttle = grid;

        var shuttleComp = EnsureComp<DeededShuttleComponent>(grid);
        shuttleComp.DeedHolder = idCard.Value;

        if (TryComp<AccessComponent>(idCard.Value, out var accessComp))
        {
            List<ProtoId<AccessLevelPrototype>> newAccess =
            [
                .. accessComp.Tags,
                .. registrarComp.NewAccessLevels,
            ];
            _access.TrySetTags(idCard.Value, newAccess, accessComp);
        }

        if (TryComp<ActorComponent>(user, out var actorComp))
        {
            var prefs = _preferences.GetPreferences(actorComp.PlayerSession.UserId);
            var profile = prefs.SelectedCharacter;

            var fingerprint = TryComp<FingerprintComponent>(user, out var fingerprintComp)
                ? fingerprintComp.Fingerprint
                : null;

            var dna = TryComp<DnaComponent>(user, out var dnaComp)
                ? dnaComp.DNA
                : null;

            _records.CreateGeneralRecord(
                (station, recordsComp),
                idCard.Value,
                idCard.Value.Comp.FullName ?? Loc.GetString("generic-unknown-title"),
                profile.Age,
                profile.Species,
                profile.Gender,
                registrarComp.RecordJob,
                fingerprint,
                dna,
                profile
            );
        }

        _audio.PlayPvs(registrarComp.ConfirmSound, registrar);
        _popup.PopupEntity(Loc.GetString("shuttle-registrar-grid-claimed", ("gridName", shuttleName)), registrar, user);

        UpdateUserInterface(registrar, registrarComp);
    }

    private void UpdateUserInterface(EntityUid registrar, ShuttleRegistrarComponent? registrarComp = null)
    {
        if (!Resolve(registrar, ref registrarComp)
            || !_userInterface.HasUi(registrar, ShuttleRegistrarUiKey.Key))
            return;

        var claimableGrids = GetClaimableGrids(registrar, registrarComp);

        var registrarTransform = Transform(registrar);
        var navState = new NavInterfaceState(
            registrarComp.Range,
            GetNetCoordinates(registrarTransform.Coordinates),
            registrarTransform.LocalRotation,
            []
        );

        var canClaim = CanClaim(registrar, registrarComp, out var idCard, out var shuttleName);

        var state = new ShuttleRegistrarWindowInterfaceState(
            claimableGrids,
            navState,
            idCard != null,
            canClaim,
            shuttleName
        );

        _userInterface.SetUiState(registrar, ShuttleRegistrarUiKey.Key, state);
    }

    private bool CanClaim(
        EntityUid registrar,
        ShuttleRegistrarComponent registrarComp,
        [NotNullWhen(true)] out Entity<IdCardComponent>? idCard,
        out string? shuttleName
    )
    {
        var idUid = _slots.GetItemOrNull(registrar, registrarComp.IdContainerId);

        if (!TryComp<IdCardComponent>(idUid, out var idComp))
        {
            idCard = null;
            shuttleName = null;
            return false;
        }

        idCard = (idUid.Value, idComp);

        if (TryComp<ShuttleDeedHolderComponent>(idUid, out var idHolderComp)
            && Exists(idHolderComp.Shuttle))
        {
            shuttleName = MetaData(idHolderComp.Shuttle.Value).EntityName;
            return false;
        }

        shuttleName = null;
        return true;
    }

    private bool GridClaimable(
        EntityUid registrar,
        ShuttleRegistrarComponent registrarComp,
        EntityUid grid
    )
    {
        if (HasComp<DeededShuttleComponent>(grid)
            || Exists(_station.GetOwningStation(grid)))
            return false;

        var registrarTransform = Transform(registrar);
        var consoleQuery =
            EntityQueryEnumerator<ShuttleConsoleComponent, ApcPowerReceiverComponent, TransformComponent>();

        while (consoleQuery.MoveNext(out var _, out var _, out var apcComp, out var consoleTransform))
        {
            if (consoleTransform.GridUid != grid
                || !apcComp.Powered)
                continue;

            if (_transform.InRange(consoleTransform.Coordinates, registrarTransform.Coordinates, registrarComp.Range))
                return true;
        }

        return false;
    }

    private HashSet<NetEntity> GetClaimableGrids(
        EntityUid registrar,
        ShuttleRegistrarComponent registrarComp
    )
    {
        var claimableGrids = new HashSet<NetEntity>();
        var registrarTransform = Transform(registrar);
        var consoleQuery =
            EntityQueryEnumerator<ShuttleConsoleComponent, ApcPowerReceiverComponent, TransformComponent>();

        while (consoleQuery.MoveNext(out var _, out var _, out var apcComp, out var consoleTransform))
        {
            if (!apcComp.Powered
                || !Exists(consoleTransform.GridUid))
                continue;

            var grid = consoleTransform.GridUid.Value;

            if (HasComp<DeededShuttleComponent>(grid)
                || Exists(_station.GetOwningStation(grid)))
                continue;

            if (!_transform.InRange(consoleTransform.Coordinates, registrarTransform.Coordinates, registrarComp.Range))
                continue;

            claimableGrids.Add(GetNetEntity(grid));
        }

        return claimableGrids;
    }
}
