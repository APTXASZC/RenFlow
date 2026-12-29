using System;
using System.Collections.Generic;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Ports;
using Nindoryu.Application.Queries;
using Nindoryu.Domain.World;

namespace Nindoryu.Application.Presentation
{
    /// <summary>
    /// 聚合式只读主界面快照 DTO，供 Unity UI / 调试面板一次性绑定。
    /// </summary>
    public sealed class GameHudSnapshotDto
    {
        public WorldSummaryDto WorldSummary { get; set; }
        public PlayerDashboardDto PlayerDashboard { get; set; }
        public CharacterSheetDto HeroSheet { get; set; }
        public PortraitAppearanceDescriptor HeroPortrait { get; set; }
        public ClanDashboardDto ManagedClan { get; set; }
        public VillageDashboardDto ManagedVillage { get; set; }
        public int PendingEventCount { get; set; }
        public int PendingBattleCount { get; set; }
        public int ActiveBountyCount { get; set; }
        public int OrganizationCount { get; set; }
    }

    /// <summary>
    /// 主界面视图契约接口（由 UnityHudViewBridge 或测试桩实现）。
    /// </summary>
    public interface IGameHudView
    {
        void Render(GameHudSnapshotDto snapshot);
        void ShowCommandFeedback(CommandResult result);
    }

    /// <summary>
    /// 主界面 MVP Presenter：统一订阅 EventBus 推送只读快照，并将所有用户操作转为受控 Command。
    /// </summary>
    public sealed class GameHudPresenter : IDisposable
    {
        private readonly GameSession _session;
        private readonly IGameHudView _view;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private bool _disposed;

        public GameHudSnapshotDto LatestSnapshot { get; private set; }

        public GameHudPresenter(GameSession session, IGameHudView view)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _view = view ?? throw new ArgumentNullException(nameof(view));

            _subscriptions.Add(_session.EventBus.Subscribe<WorldGeneratedEvent>(_ => Refresh()));
            _subscriptions.Add(_session.EventBus.Subscribe<DayAdvancedEvent>(_ => Refresh()));
            _subscriptions.Add(_session.EventBus.Subscribe<ViewModeChangedEvent>(_ => Refresh()));
            _subscriptions.Add(_session.EventBus.Subscribe<CharacterDefectedEvent>(_ => Refresh()));
            _subscriptions.Add(_session.EventBus.Subscribe<SummonContractSignedEvent>(_ => Refresh()));
            _subscriptions.Add(_session.EventBus.Subscribe<SuccessionOccurredEvent>(_ => Refresh()));

            if (_session.ActiveWorld != null)
            {
                Refresh();
            }
        }

        public GameHudSnapshotDto CaptureSnapshot()
        {
            if (_session.ActiveWorld == null || _session.Queries == null)
            {
                return null;
            }

            WorldSummaryDto summary = _session.GetWorldSummary();
            PlayerDashboardDto player = _session.Queries.GetPlayerDashboard();
            CharacterSheetDto hero = player != null && player.ControlledCharacterId.IsValid
                ? _session.Queries.GetCharacterSheet(player.ControlledCharacterId)
                : null;
            PortraitAppearanceDescriptor portrait = hero != null
                ? PortraitDescriptorBuilder.Build(hero)
                : null;

            ClanDashboardDto clan = player != null && player.ManagedClanId.IsValid
                ? _session.Queries.GetClanDashboard(player.ManagedClanId)
                : null;
            VillageDashboardDto village = player != null && player.ManagedVillageId.IsValid
                ? _session.Queries.GetVillageDashboard(player.ManagedVillageId, 6)
                : null;

            return new GameHudSnapshotDto
            {
                WorldSummary = summary,
                PlayerDashboard = player,
                HeroSheet = hero,
                HeroPortrait = portrait,
                ManagedClan = clan,
                ManagedVillage = village,
                PendingEventCount = _session.Queries.GetUnresolvedEvents().Count,
                PendingBattleCount = _session.Queries.GetPendingBattleMissions().Count,
                ActiveBountyCount = _session.Queries.GetBountyBoard().Count,
                OrganizationCount = _session.Queries.GetOrganizations().Count
            };
        }

        public void Refresh()
        {
            if (_disposed || _session.ActiveWorld == null)
            {
                return;
            }

            LatestSnapshot = CaptureSnapshot();
            if (LatestSnapshot != null)
            {
                _view.Render(LatestSnapshot);
            }
        }

        public CommandResult Dispatch(IGameCommand command)
        {
            if (_disposed)
            {
                return CommandResult.Fail("PRESENTER_DISPOSED", "HUD presenter has been disposed.");
            }

            CommandResult result = _session.ExecuteCommand(command);
            _view.ShowCommandFeedback(result);
            Refresh();
            return result;
        }

        public void AdvanceDays(int days)
        {
            if (_disposed || days <= 0) return;
            _session.AdvanceDays(days);
        }

        public SaveManifest SaveSlot(string slotName)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(GameHudPresenter));
            SaveManifest manifest = _session.SaveToSlot(slotName);
            _view.ShowCommandFeedback(CommandResult.Ok("已保存槽位: " + slotName));
            return manifest;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _subscriptions.Count; i++)
            {
                _subscriptions[i].Dispose();
            }
            _subscriptions.Clear();
        }
    }
}
