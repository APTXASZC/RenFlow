using System.Collections.Generic;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Coordinators;
using Nindoryu.Application.Presentation;
using Nindoryu.Application.Queries;
using Nindoryu.Core.Common;
using Nindoryu.Domain.Characters;
using Nindoryu.Domain.Clans;
using Nindoryu.Domain.Missions;
using Nindoryu.Domain.Player;
using Nindoryu.Domain.Villages;
using Nindoryu.Presentation.Battle;
using Nindoryu.Presentation.Bootstrap;
using Nindoryu.Presentation.Portraits;
using Nindoryu.Presentation.UI;
using UnityEngine;

namespace Nindoryu.Presentation.Greybox
{
    /// <summary>
    /// 团结引擎 / Unity 零美术全闭环可玩灰盒主入口。
    /// 挂载到空场景任意物体即可点击 Play 完整体验：修炼、学技、通灵、任务/事件、悬赏、家族政治、忍村外交、100 区域大地图与 10×10 SRPG 战棋。
    /// </summary>
    [RequireComponent(typeof(GameBootstrap))]
    public sealed class NindoryuGreyboxLauncher : MonoBehaviour, IGameHudView
    {
        private enum GreyboxTab
        {
            Hero = 0,
            Missions = 1,
            Clan = 2,
            Village = 3,
            WorldMap = 4,
            Battle = 5
        }

        [SerializeField] private string quickSaveSlot = "greybox_quick";

        private GameBootstrap _bootstrap;
        private GameHudPresenter _presenter;
        private UnityPortraitBridge _portraitBridge;
        private UnityBattlePresentationBridge _battleSink;
        private readonly GreyboxGuiStyles _styles = new GreyboxGuiStyles();
        private readonly UnityWorldMapGreyboxController _mapController = new UnityWorldMapGreyboxController();
        private readonly UnityBattleBoardGreyboxController _battleController = new UnityBattleBoardGreyboxController();

        private GreyboxTab _tab = GreyboxTab.Hero;
        private GameHudSnapshotDto _snapshot;
        private string _lastFeedback = "已就绪：全部操作严格通过 CommandDispatcher 执行。";
        private bool _lastFeedbackOk = true;
        private Vector2 _scroll;
        private int _taxInputPermille = 100;

        private void Start()
        {
            _bootstrap = GetComponent<GameBootstrap>();
            _portraitBridge = GetComponent<UnityPortraitBridge>() ?? gameObject.AddComponent<UnityPortraitBridge>();
            _battleSink = GetComponent<UnityBattlePresentationBridge>() ?? gameObject.AddComponent<UnityBattlePresentationBridge>();

            // 避免旧调试浮窗与灰盒工作台重叠
            UnityHudViewBridge oldBridge = GetComponent<UnityHudViewBridge>();
            if (oldBridge != null)
            {
                oldBridge.ShowDebugOverlay = false;
            }

            if (_bootstrap != null && _bootstrap.Session != null)
            {
                _presenter = _bootstrap.CreateHudPresenter(this);
            }
        }

        private void OnDestroy()
        {
            if (_presenter != null)
            {
                _presenter.Dispose();
                _presenter = null;
            }
            _styles.Dispose();
        }

        public void Render(GameHudSnapshotDto snapshot)
        {
            _snapshot = snapshot;
            if (snapshot != null && snapshot.HeroPortrait != null && _portraitBridge != null)
            {
                _portraitBridge.Apply(snapshot.HeroPortrait);
            }
            if (snapshot != null && snapshot.ManagedVillage != null)
            {
                _taxInputPermille = snapshot.ManagedVillage.TaxRatePermille;
            }
        }

        public void ShowCommandFeedback(CommandResult result)
        {
            _lastFeedbackOk = result.Success;
            _lastFeedback = result.Success
                ? "[成功] " + result.Message
                : "[拒绝:" + result.ErrorCode + "] " + result.Message;
        }

        private void OnGUI()
        {
            if (_snapshot == null || _presenter == null || _bootstrap == null || _bootstrap.Session == null)
            {
                return;
            }

            _styles.EnsureInitialized();

            float margin = 8f;
            Rect root = new Rect(margin, margin, Screen.width - margin * 2f, Screen.height - margin * 2f);
            _styles.DrawSolidRect(root, _styles.BgPanel);
            _styles.DrawOutlineRect(root, _styles.Border, 1f);

            // 顶部栏
            Rect headerRect = new Rect(root.x + 10f, root.y + 8f, root.width - 20f, 34f);
            GUILayout.BeginArea(headerRect);
            GUILayout.BeginHorizontal();
            WorldSummaryDto ws = _snapshot.WorldSummary;
            GUILayout.Label("忍道流 · " + ws.WorldName + "  " + ws.CurrentDate + "  (" + ws.CountryCount + "国/" + ws.RegionCount + "域/" + ws.CharacterCount + "人)", _styles.HeaderStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("+1天", _styles.SmallButtonStyle)) _presenter.AdvanceDays(1);
            if (GUILayout.Button("+30天", _styles.SmallButtonStyle)) _presenter.AdvanceDays(30);
            if (GUILayout.Button("+360天", _styles.SmallButtonStyle)) _presenter.AdvanceDays(360);
            if (GUILayout.Button("存档", _styles.SmallButtonStyle)) _presenter.SaveSlot(quickSaveSlot);
            if (GUILayout.Button("读档", _styles.SmallButtonStyle))
            {
                _bootstrap.LoadSlot(quickSaveSlot);
                _presenter.Dispose();
                _presenter = _bootstrap.CreateHudPresenter(this);
                ShowCommandFeedback(CommandResult.Ok("已读取存档: " + quickSaveSlot));
            }
            if (GUILayout.Button("新开大世界(10年史)", _styles.SmallButtonStyle))
            {
                _bootstrap.StartNewWorldPreset(20261228, true, 10);
                _presenter.Dispose();
                _presenter = _bootstrap.CreateHudPresenter(this);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // 标签栏
            Rect tabRect = new Rect(root.x + 10f, root.y + 44f, root.width - 20f, 30f);
            GUILayout.BeginArea(tabRect);
            GUILayout.BeginHorizontal();
            DrawTabButton("主角・修炼・通灵", GreyboxTab.Hero);
            DrawTabButton("任务(" + _snapshot.PendingBattleCount + "战)・事件(" + _snapshot.PendingEventCount + ")・悬赏(" + _snapshot.ActiveBountyCount + ")", GreyboxTab.Missions);
            DrawTabButton("忍族与政治", GreyboxTab.Clan);
            DrawTabButton("忍村与外交", GreyboxTab.Village);
            DrawTabButton("大地图与秘境", GreyboxTab.WorldMap);
            DrawTabButton("SRPG 战棋场", GreyboxTab.Battle);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // 主内容区
            Rect bodyRect = new Rect(root.x + 10f, root.y + 80f, root.width - 20f, root.height - 112f);
            if (_tab == GreyboxTab.WorldMap)
            {
                _mapController.Draw(bodyRect, _bootstrap.Session, _styles, DispatchAndShow);
            }
            else if (_tab == GreyboxTab.Battle)
            {
                _battleController.Draw(bodyRect, _bootstrap.Session, _battleSink, _styles, DispatchAndShow);
            }
            else
            {
                GUILayout.BeginArea(bodyRect);
                _scroll = GUILayout.BeginScrollView(_scroll);
                switch (_tab)
                {
                    case GreyboxTab.Hero: DrawHeroTab(); break;
                    case GreyboxTab.Missions: DrawMissionsTab(); break;
                    case GreyboxTab.Clan: DrawClanTab(); break;
                    case GreyboxTab.Village: DrawVillageTab(); break;
                }
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }

            // 底部状态回显栏
            Rect footerRect = new Rect(root.x + 10f, root.yMax - 26f, root.width - 20f, 22f);
            Color prevColor = GUI.color;
            GUI.color = _lastFeedbackOk ? _styles.Good : _styles.Bad;
            GUI.Label(footerRect, _lastFeedback, _styles.LabelStyle);
            GUI.color = prevColor;
        }

        private void DrawTabButton(string label, GreyboxTab tab)
        {
            GUIStyle st = _tab == tab ? _styles.ActiveButtonStyle : _styles.ButtonStyle;
            if (GUILayout.Button(label, st))
            {
                _tab = tab;
            }
        }

        private void DispatchAndShow(CommandResult result)
        {
            ShowCommandFeedback(result);
            _presenter.Refresh();
        }

        private void DrawHeroTab()
        {
            CharacterSheetDto h = _snapshot.HeroSheet;
            if (h == null) return;

            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label(h.Name + " · " + h.AgeYears + "岁 · " + h.NinjaRank + " · 战力 " + h.PowerRank + " (" + h.PowerScore.ToString("F1") + ")", _styles.HeaderStyle);
            GUILayout.Label("所属: " + (h.IsRogue ? "叛忍(" + h.OrganizationName + ", 悬赏 " + h.Bounty + ")" : h.VillageName + " / " + h.ClanName), _styles.LabelStyle);
            GUILayout.Label("血统: " + h.BloodlineName + " (" + h.BloodlinePurity + "%)" + (h.IsBloodlineAwakened ? " [已觉醒]" : " [未觉醒]") +
                "  · 通灵契约: " + (string.IsNullOrEmpty(h.SummonContractName) ? "未缔结" : h.SummonContractName), _styles.LabelStyle);
            GUILayout.Label("六维: 体" + h.Body + " 敏" + h.Agility + " 精" + h.Mind + " 感" + h.Perception + " 查" + h.ChakraPool + " 控" + h.ChakraControl +
                "  | 疲劳 " + h.Fatigue + " 伤势 " + h.InjurySeverity + " 财富 " + h.Wealth, _styles.LabelStyle);

            if (_portraitBridge != null && _portraitBridge.CurrentAppearance != null)
            {
                PortraitAppearanceDescriptor p = _portraitBridge.CurrentAppearance;
                GUILayout.Label("纸娃娃槽位: Body=" + p.BodyBuildTag + "  Hair=#" + p.HairStyleIndex + "(" + p.HairColorHex + ")  Eye=" + p.EyeStyleTag +
                    "  Outfit=" + p.OutfitTag + "  Aura=" + p.AuraEffectTag, _styles.MutedStyle);
            }
            GUILayout.EndVertical();

            // 修炼操作
            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label("修炼队列 (" + h.TrainingQueue.Count + " 项)", _styles.SubHeaderStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("体魄强化(7日)", _styles.SmallButtonStyle)) _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.BodyConditioning, 7)));
            if (GUILayout.Button("精神凝聚(7日)", _styles.SmallButtonStyle)) _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.MentalFocus, 7)));
            if (GUILayout.Button("查克拉提炼(7日)", _styles.SmallButtonStyle)) _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.ChakraRefining, 7)));
            if (GUILayout.Button("控制力精修(7日)", _styles.SmallButtonStyle)) _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.ChakraControlPractice, 7)));
            if (GUILayout.Button("休养(3日)", _styles.SmallButtonStyle)) _presenter.Dispatch(new EnqueueTrainingCommand(h.Id, new TrainingTask(TrainingType.Rest, 3)));
            if (GUILayout.Button("清空队列", _styles.SmallButtonStyle)) _presenter.Dispatch(new ClearTrainingQueueCommand(h.Id));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            // 通灵契约
            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label("缔结通灵契约", _styles.SubHeaderStyle);
            IReadOnlyList<SummonEntryDto> summons = _bootstrap.Session.Queries.GetSummonCatalogSummary();
            GUILayout.BeginHorizontal();
            for (int i = 0; i < summons.Count; i++)
            {
                SummonEntryDto s = summons[i];
                if (GUILayout.Button(s.Name + " (" + s.ContractFee + ")", _styles.SmallButtonStyle))
                {
                    _presenter.Dispatch(new SignSummonContractCommand(h.Id, s.SummonId));
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            // 可学习忍术
            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label("可研习忍术（含 A/S 与血继秘术）", _styles.SubHeaderStyle);
            IReadOnlyList<LearnableSkillDto> learnable = _bootstrap.Session.Queries.GetLearnableSkills(h.Id);
            int shown = 0;
            for (int i = 0; i < learnable.Count && shown < 10; i++)
            {
                LearnableSkillDto ls = learnable[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label("[" + ls.Rank + "] " + ls.Name + " (" + ls.Element + ")" + (ls.CanLearn ? " ✓" : " [条件未足]"), _styles.LabelStyle);
                if (GUILayout.Button("学习", _styles.SmallButtonStyle, GUILayout.Width(64)))
                {
                    _presenter.Dispatch(new LearnNinjaSkillCommand(h.Id, ls.SkillId));
                }
                GUILayout.EndHorizontal();
                shown++;
            }
            GUILayout.EndVertical();

            // 叛逃与传记
            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("近期传记 (" + h.Biography.Count + " 条)", _styles.SubHeaderStyle);
            GUILayout.FlexibleSpace();
            if (!h.IsRogue && GUILayout.Button("叛逃离村", _styles.SmallButtonStyle, GUILayout.Width(90)))
            {
                _presenter.Dispatch(new DefectCharacterCommand(h.Id));
            }
            GUILayout.EndHorizontal();
            int bioStart = Mathf.Max(0, h.Biography.Count - 5);
            for (int i = h.Biography.Count - 1; i >= bioStart; i--)
            {
                GUILayout.Label("[" + h.Biography[i].OccurredDate + "] " + h.Biography[i].Summary, _styles.MutedStyle);
            }
            GUILayout.EndVertical();
        }

        private void DrawMissionsTab()
        {
            EntityId villageId = _snapshot.HeroSheet != null ? _snapshot.HeroSheet.VillageId : EntityId.None;
            EntityId clanId = _snapshot.PlayerDashboard != null ? _snapshot.PlayerDashboard.ManagedClanId : EntityId.None;

            // 待处理事件
            IReadOnlyList<PendingWorldEventDto> events = _bootstrap.Session.Queries.GetUnresolvedEvents();
            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label("待处理世界事件 (" + events.Count + ")", _styles.SubHeaderStyle);
            for (int i = 0; i < events.Count; i++)
            {
                PendingWorldEventDto ev = events[i];
                GUILayout.Label("【" + ev.Title + "】 " + ev.Description, _styles.LabelStyle);
                GUILayout.BeginHorizontal();
                for (int o = 0; o < ev.Options.Count; o++)
                {
                    if (GUILayout.Button(ev.Options[o].Label, _styles.SmallButtonStyle))
                    {
                        _presenter.Dispatch(new ResolveWorldEventCommand(ev.EventId, ev.Options[o].OptionId));
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            // 任务板
            if (villageId.IsValid)
            {
                IReadOnlyList<MissionBoardItemDto> missions = _bootstrap.Session.Queries.GetVillageMissionBoard(villageId, false);
                GUILayout.BeginVertical(_styles.CardStyle);
                GUILayout.Label("本村任务板 (" + missions.Count + ")", _styles.SubHeaderStyle);
                for (int i = 0; i < missions.Count; i++)
                {
                    MissionBoardItemDto m = missions[i];
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("[" + m.Rank + "] " + m.Title + " · " + m.Status + " · 赏金 " + m.WealthReward, _styles.LabelStyle);
                    if (m.Status == MissionStatus.Available && _snapshot.HeroSheet != null)
                    {
                        if (GUILayout.Button("自动派遣", _styles.SmallButtonStyle, GUILayout.Width(76)))
                        {
                            _presenter.Dispatch(new DispatchMissionCommand(m.MissionId, new[] { _snapshot.HeroSheet.Id }, MissionResolutionMode.AutoResolve, clanId));
                        }
                        if (m.RequiresBattle && GUILayout.Button("手动战棋", _styles.SmallButtonStyle, GUILayout.Width(76)))
                        {
                            _presenter.Dispatch(new DispatchMissionCommand(m.MissionId, new[] { _snapshot.HeroSheet.Id }, MissionResolutionMode.ManualBattle, clanId));
                        }
                    }
                    else if (m.Status == MissionStatus.PendingBattle)
                    {
                        if (GUILayout.Button("进入战棋", _styles.ActiveButtonStyle, GUILayout.Width(76)))
                        {
                            _battleController.StartMissionBattle(_bootstrap.Session, m.MissionId, _battleSink);
                            _tab = GreyboxTab.Battle;
                        }
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }

            // 悬赏榜
            IReadOnlyList<BountyBoardEntryDto> bounties = _bootstrap.Session.Queries.GetBountyBoard();
            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label("官方悬赏榜 (" + bounties.Count + ")", _styles.SubHeaderStyle);
            for (int i = 0; i < bounties.Count; i++)
            {
                BountyBoardEntryDto b = bounties[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(b.Name + " · " + b.OrganizationName + " · 战力 " + b.PowerScore.ToString("F1") + " · 赏金 " + b.Bounty, _styles.LabelStyle);
                if (_snapshot.HeroSheet != null && !_snapshot.HeroSheet.IsRogue && GUILayout.Button("追剿", _styles.SmallButtonStyle, GUILayout.Width(64)))
                {
                    _presenter.Dispatch(new HuntRogueBountyCommand(_snapshot.HeroSheet.Id, b.CharacterId, clanId));
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawClanTab()
        {
            ClanDashboardDto clan = _snapshot.ManagedClan;
            if (clan == null)
            {
                GUILayout.Label("当前无忍族管理权限（可切回个人视角或先加入忍族）。", _styles.LabelStyle);
                return;
            }

            ClanPoliticsDto pol = _bootstrap.Session.Queries.GetClanPolitics(clan.ClanId);
            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label(clan.ClanName + " · 资金 " + clan.Wealth + " · 声望 " + clan.Reputation + " · 稳定度 " + clan.Stability, _styles.HeaderStyle);
            if (pol != null)
            {
                GUILayout.Label("继承法: " + pol.SuccessionLawName + "  · 族长: " + pol.LeaderName + "  · 继承人: " + pol.HeirName, _styles.LabelStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("提议指定继承制", _styles.SmallButtonStyle)) _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.DesignatedHeir));
                if (GUILayout.Button("提议择优继承制", _styles.SmallButtonStyle)) _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.Meritocracy));
                if (GUILayout.Button("提议血统长幼制", _styles.SmallButtonStyle)) _presenter.Dispatch(new ChangeSuccessionLawCommand(clan.ClanId, ClanSuccessionLaw.BloodlineSeniority));
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label("族人名录 (" + clan.AliveMemberCount + " 在世)", _styles.SubHeaderStyle);
            for (int i = 0; i < clan.Members.Count; i++)
            {
                CharacterBriefDto m = clan.Members[i];
                if (!m.IsAlive) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label(m.Name + " · " + m.AgeYears + "岁 · " + m.ClanRole + " · 忠诚 " + m.ClanLoyalty + " · 战力 " + m.PowerRank, _styles.LabelStyle);
                if (GUILayout.Button("发100津贴", _styles.SmallButtonStyle, GUILayout.Width(76))) _presenter.Dispatch(new GrantClanAllowanceCommand(clan.ClanId, m.Id, 100));
                if (m.ClanRole != ClanRole.Elder && GUILayout.Button("任长老", _styles.SmallButtonStyle, GUILayout.Width(60))) _presenter.Dispatch(new AppointClanElderCommand(clan.ClanId, m.Id));
                if (m.ClanRole == ClanRole.Elder && GUILayout.Button("罢长老", _styles.SmallButtonStyle, GUILayout.Width(60))) _presenter.Dispatch(new DismissClanElderCommand(clan.ClanId, m.Id));
                if (_snapshot.HeroSheet != null && m.Id != _snapshot.HeroSheet.Id && GUILayout.Button("切主控", _styles.SmallButtonStyle, GUILayout.Width(60)))
                {
                    _presenter.Dispatch(new SwitchControlledCharacterCommand(_snapshot.HeroSheet.Id, m.Id));
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawVillageTab()
        {
            EntityId vid = _snapshot.ManagedVillage != null
                ? _snapshot.ManagedVillage.VillageId
                : (_snapshot.HeroSheet != null ? _snapshot.HeroSheet.VillageId : EntityId.None);
            if (!vid.IsValid)
            {
                GUILayout.Label("当前角色无所属忍村。", _styles.LabelStyle);
                return;
            }

            VillageDashboardDto v = _bootstrap.Session.Queries.GetVillageDashboard(vid, 6);
            VillageDiplomacyDto dip = _bootstrap.Session.Queries.GetVillageDiplomacy(vid);

            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label(v.VillageName + " · 村库 " + v.Treasury + " · 治安 " + v.Security + " · 税率 " + (v.TaxRatePermille / 10f).ToString("F1") + "%", _styles.HeaderStyle);
            if (v.PopulationPool != null)
            {
                GUILayout.Label("在世具名 " + v.AliveResidentCount + " · 预备役 " + v.PopulationPool.TotalReserveNinjas + " · 科研训练加成 +" + (v.FacilityTrainingBonus * 100).ToString("F0") + "%", _styles.LabelStyle);
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("调整税率(千分比): " + _taxInputPermille, _styles.LabelStyle, GUILayout.Width(160));
            _taxInputPermille = Mathf.RoundToInt(GUILayout.HorizontalSlider(_taxInputPermille, 50f, 250f, GUILayout.Width(180)));
            if (GUILayout.Button("应用税率", _styles.SmallButtonStyle, GUILayout.Width(76))) _presenter.Dispatch(new SetVillageTaxRateCommand(vid, _taxInputPermille));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.BeginVertical(_styles.CardStyle);
            GUILayout.Label("五大职能部门", _styles.SubHeaderStyle);
            for (int i = 0; i < v.Departments.Count; i++)
            {
                VillageDepartmentDto d = v.Departments[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(d.DisplayName + " Lv." + d.Level + " · 效率 " + d.EfficiencyPercent + "% · 部长: " + (string.IsNullOrEmpty(d.HeadName) ? "空缺" : d.HeadName), _styles.LabelStyle);
                if (GUILayout.Button("升级 (" + d.NextUpgradeCost + ")", _styles.SmallButtonStyle, GUILayout.Width(110)))
                {
                    _presenter.Dispatch(new UpgradeVillageDepartmentCommand(vid, d.DepartmentType));
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            if (dip != null)
            {
                GUILayout.BeginVertical(_styles.CardStyle);
                GUILayout.Label("外交关系与战争（军力 " + dip.MilitaryStrength + "）", _styles.SubHeaderStyle);
                for (int i = 0; i < dip.Relations.Count; i++)
                {
                    DiplomaticRelationDto r = dip.Relations[i];
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(r.OtherVillageName + " · " + r.StanceName + " (" + r.RelationScore + ")", _styles.LabelStyle);
                    if (GUILayout.Button("遣使", _styles.SmallButtonStyle, GUILayout.Width(52))) _presenter.Dispatch(new ImproveVillageRelationCommand(vid, r.OtherVillageId));
                    if (GUILayout.Button("结盟", _styles.SmallButtonStyle, GUILayout.Width(52))) _presenter.Dispatch(new FormVillageAllianceCommand(vid, r.OtherVillageId));
                    if (GUILayout.Button("宣战", _styles.SmallButtonStyle, GUILayout.Width(52))) _presenter.Dispatch(new DeclareVillageWarCommand(vid, r.OtherVillageId));
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }
        }
    }
}
