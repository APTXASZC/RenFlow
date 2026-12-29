using System;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Presentation;
using Nindoryu.Domain.Player;
using Nindoryu.Presentation.Bootstrap;
using UnityEngine;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// Unity 主界面只读视图绑定桥接器：仅接收只读快照 DTO 并通过 GameHudPresenter 提交受控命令。
    /// 可作为正式 UGUI / UI Toolkit 的事件数据源，也可开启零美术调试面板直接验证闭环。
    /// </summary>
    public sealed class UnityHudViewBridge : MonoBehaviour, IGameHudView
    {
        [SerializeField] private GameBootstrap bootstrap;
        [SerializeField] private bool showDebugOverlay = true;
        [SerializeField] private string quickSaveSlotName = "quick_save";

        public event Action<GameHudSnapshotDto> SnapshotUpdated;
        public event Action<CommandResult> CommandFeedbackReceived;

        public GameHudSnapshotDto CurrentSnapshot { get; private set; }
        public string LastFeedbackMessage { get; private set; } = string.Empty;

        public bool ShowDebugOverlay
        {
            get => showDebugOverlay;
            set => showDebugOverlay = value;
        }

        private GameHudPresenter _presenter;

        private void Start()
        {
            if (bootstrap == null)
            {
                bootstrap = GetComponent<GameBootstrap>();
            }
            if (bootstrap == null)
            {
                bootstrap = FindObjectOfType<GameBootstrap>();
            }

            if (bootstrap != null && bootstrap.Session != null)
            {
                _presenter = bootstrap.CreateHudPresenter(this);
            }
        }

        private void OnDestroy()
        {
            if (_presenter != null)
            {
                _presenter.Dispose();
                _presenter = null;
            }
        }

        public void Render(GameHudSnapshotDto snapshot)
        {
            CurrentSnapshot = snapshot;
            SnapshotUpdated?.Invoke(snapshot);
        }

        public void ShowCommandFeedback(CommandResult result)
        {
            LastFeedbackMessage = result.Success
                ? "[OK] " + result.Message
                : "[FAIL:" + result.ErrorCode + "] " + result.Message;
            CommandFeedbackReceived?.Invoke(result);
        }

        private void OnGUI()
        {
            if (!showDebugOverlay || CurrentSnapshot == null || _presenter == null)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(12, 12, 340, 360), GUI.skin.box);
            GUILayout.Label("《忍道流》运行时只读面板（零美术调试视图）");

            if (CurrentSnapshot.WorldSummary != null)
            {
                var ws = CurrentSnapshot.WorldSummary;
                GUILayout.Label("世界: " + ws.WorldName + "  日期: " + ws.CurrentDate);
                GUILayout.Label("规模: " + ws.CountryCount + "国 / " + ws.RegionCount + "域 / " + ws.VillageCount + "村 / " + ws.CharacterCount + "人");
            }

            if (CurrentSnapshot.HeroSheet != null)
            {
                var h = CurrentSnapshot.HeroSheet;
                GUILayout.Label("主控: " + h.Name + " (" + h.PowerRank + " " + h.PowerScore.ToString("F1") + ")");
                GUILayout.Label("血统: " + h.BloodlineName + " (" + h.BloodlinePurity + "%)" + (h.IsBloodlineAwakened ? " [已觉醒]" : string.Empty));
                if (CurrentSnapshot.HeroPortrait != null)
                {
                    var p = CurrentSnapshot.HeroPortrait;
                    GUILayout.Label("立绘槽: " + p.BodyBuildTag + " / " + p.OutfitTag + " / " + p.EyeStyleTag);
                }
            }

            if (CurrentSnapshot.ManagedClan != null)
            {
                GUILayout.Label("忍族: " + CurrentSnapshot.ManagedClan.ClanName + "  资金: " + CurrentSnapshot.ManagedClan.Wealth);
            }

            GUILayout.Label("待办: 事件 " + CurrentSnapshot.PendingEventCount + " · 战棋 " + CurrentSnapshot.PendingBattleCount + " · 悬赏 " + CurrentSnapshot.ActiveBountyCount);

            if (!string.IsNullOrEmpty(LastFeedbackMessage))
            {
                GUILayout.Label(LastFeedbackMessage);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1 天")) _presenter.AdvanceDays(1);
            if (GUILayout.Button("+30 天")) _presenter.AdvanceDays(30);
            if (GUILayout.Button("快速存档")) _presenter.SaveSlot(quickSaveSlotName);
            GUILayout.EndHorizontal();

            if (CurrentSnapshot.PlayerDashboard != null)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("个人视角"))
                {
                    _presenter.Dispatch(new SwitchViewModeCommand(PlayerViewMode.Personal, CurrentSnapshot.PlayerDashboard.ControlledCharacterId));
                }
                if (GUILayout.Button("忍族视角") && CurrentSnapshot.PlayerDashboard.CanAccessClanView)
                {
                    _presenter.Dispatch(new SwitchViewModeCommand(PlayerViewMode.Clan, CurrentSnapshot.PlayerDashboard.ManagedClanId));
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.EndArea();
        }
    }
}
