using System;
using System.Collections.Generic;
using Nindoryu.Application.Commands;
using Nindoryu.Application.Queries;
using Nindoryu.Domain.NinjaArts;
using UnityEngine;
using UnityEngine.UI;

namespace Nindoryu.Presentation.UI
{
    /// <summary>
    /// 商业级忍术秘卷视图：支持分类筛选（全部/忍术/体术/幻术/特殊能力）、排序、实时搜索，
    /// 统一呈现已掌握技能（含等级/熟练度条）与可研习技能（含学习门槛与一键学习），
    /// 并配有独立的技能战术详情面板。
    /// </summary>
    public sealed class WafuSkillCodexView : MonoBehaviour
    {
        private enum SkillCategoryFilter
        {
            All = 0,
            Ninjutsu = 1,
            Taijutsu = 2,
            Genjutsu = 3,
            Special = 4
        }

        private enum SkillSortMode
        {
            RankDesc = 0,
            Learnability = 1,
            NameAsc = 2
        }

        private sealed class CodexItem
        {
            public string SkillId;
            public string Name;
            public string Description;
            public SkillRank Rank;
            public SkillType SkillType;
            public ChakraElement Element;
            public int ChakraCost;
            public int Cooldown;
            public int MinRange;
            public int MaxRange;
            public AreaShape AreaShape;
            public bool IsLearned;
            public int Level;
            public int Proficiency;
            public bool CanLearn;
            public int RequiredBody;
            public int RequiredMind;
            public int RequiredChakraControl;
            public string RequiredBloodlineId;
            public bool RequiresSummonContract;
        }

        private WafuUiFactory _ui;
        private Action<IGameCommand> _dispatch;

        private RectTransform _filterRow;
        private RectTransform _listContent;
        private RectTransform _detailRoot;
        private InputField _searchInput;
        private Text _sortBtnLabel;
        private Text _countLabel;

        private CharacterSheetDto _hero;
        private IReadOnlyList<LearnableSkillDto> _learnable = new LearnableSkillDto[0];

        private SkillCategoryFilter _filter = SkillCategoryFilter.All;
        private SkillSortMode _sort = SkillSortMode.RankDesc;
        private string _searchQuery = string.Empty;
        private string _selectedSkillId = string.Empty;
        private readonly List<CodexItem> _merged = new List<CodexItem>();

        public void Initialize(WafuUiFactory ui, Action<IGameCommand> dispatchCommand)
        {
            _ui = ui;
            _dispatch = dispatchCommand;
            BuildPersistentChrome();
        }

        public void BindData(CharacterSheetDto hero, IReadOnlyList<LearnableSkillDto> learnable)
        {
            _hero = hero;
            _learnable = learnable ?? new LearnableSkillDto[0];
            if (_ui == null) return;
            RebuildMergedItems();
            RebuildFilterTabs();
            RebuildList();
            RebuildDetailPanel();
        }

        private void BuildPersistentChrome()
        {
            WafuUiFactory.ClearChildren(transform);
            VerticalLayoutGroup rootVlg = _ui.AddVerticalLayout(gameObject, 8f, null, TextAnchor.UpperLeft, true, false);
            rootVlg.childForceExpandHeight = false;

            // 分类筛选栏（下划线式，轻量克制）
            _filterRow = _ui.CreateContainer(transform, "FilterTabs");
            _ui.AddHorizontalLayout(_filterRow.gameObject, 2f, null, TextAnchor.MiddleLeft, true, false);
            WafuUiFactory.SetLayout(_filterRow.gameObject, minH: 30f, prefH: 30f);

            // 搜索与排序工具行（持久化不销毁，防止打字失焦）
            RectTransform searchRow = _ui.CreateContainer(transform, "SearchRow");
            _ui.AddHorizontalLayout(searchRow.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
            WafuUiFactory.SetLayout(searchRow.gameObject, minH: 30f, prefH: 30f);

            _searchInput = _ui.CreateSearchInput(searchRow, "搜索忍术 / 属性 / 名称...", string.Empty, q =>
            {
                _searchQuery = q ?? string.Empty;
                RebuildList();
            }, 30f);

            Button sortBtn = _ui.CreateButton(searchRow, "SortBtn", "排序: 品阶", WafuPalette.BgElevated, WafuPalette.AccentGold, () =>
            {
                _sort = (SkillSortMode)(((int)_sort + 1) % 3);
                UpdateSortLabel();
                RebuildList();
            }, WafuType.Caption, 30f, 96f, WafuPalette.Hairline);
            _sortBtnLabel = sortBtn.GetComponentInChildren<Text>();

            _countLabel = _ui.CreateText(searchRow, "Count", "0 项", WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleRight, false);
            WafuUiFactory.SetLayout(_countLabel.gameObject, minW: 54f, prefW: 58f);

            // 中部技能列表滚动区
            ScrollRect scroll = _ui.CreateScrollView(transform, "SkillCodexScroll", spacing: 5f, padding: 2);
            WafuUiFactory.SetLayout(scroll.gameObject, flexH: 1f, minH: 170f);
            _listContent = scroll.content;

            // 独立技能详情面板
            Image detailBg = _ui.CreatePanel(transform, "SkillDetailPanel", WafuPalette.BgSecondary, _ui.RoundedCardSprite, true, false);
            WafuUiFactory.SetLayout(detailBg.gameObject, minH: 148f, prefH: 158f);
            Image topLine = _ui.CreatePanel(detailBg.transform, "TopLine", WafuPalette.Hairline, _ui.SolidSprite, false, false);
            topLine.rectTransform.anchorMin = new Vector2(0f, 1f);
            topLine.rectTransform.anchorMax = new Vector2(1f, 1f);
            topLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            topLine.rectTransform.sizeDelta = new Vector2(0f, 1f);
            WafuUiFactory.IgnoreLayout(topLine.gameObject);

            _ui.AddVerticalLayout(detailBg.gameObject, 6f, new RectOffset(14, 14, 11, 11), TextAnchor.UpperLeft, true, false);
            _detailRoot = detailBg.rectTransform;

            RebuildFilterTabs();
            UpdateSortLabel();
        }

        private void UpdateSortLabel()
        {
            if (_sortBtnLabel == null) return;
            switch (_sort)
            {
                case SkillSortMode.RankDesc: _sortBtnLabel.text = "排序: 品阶"; break;
                case SkillSortMode.Learnability: _sortBtnLabel.text = "排序: 状态"; break;
                default: _sortBtnLabel.text = "排序: 名称"; break;
            }
        }

        private void RebuildFilterTabs()
        {
            WafuUiFactory.ClearChildren(_filterRow);
            AddFilterTab("全部", SkillCategoryFilter.All);
            AddFilterTab("忍术", SkillCategoryFilter.Ninjutsu);
            AddFilterTab("体术", SkillCategoryFilter.Taijutsu);
            AddFilterTab("幻术", SkillCategoryFilter.Genjutsu);
            AddFilterTab("特殊能力", SkillCategoryFilter.Special);
        }

        private void AddFilterTab(string label, SkillCategoryFilter f)
        {
            _ui.CreateSegmentedTabButton(_filterRow, "F_" + f, label, _filter == f, () =>
            {
                _filter = f;
                RebuildFilterTabs();
                RebuildList();
            }, WafuType.Caption, 30f);
        }

        private void RebuildMergedItems()
        {
            _merged.Clear();
            if (_hero == null) return;

            for (int i = 0; i < _hero.Skills.Count; i++)
            {
                SkillEntryDto s = _hero.Skills[i];
                _merged.Add(new CodexItem
                {
                    SkillId = s.SkillId,
                    Name = s.Name,
                    Description = s.Description,
                    Rank = s.Rank,
                    SkillType = s.SkillType,
                    Element = s.Element,
                    ChakraCost = s.ChakraCost,
                    Cooldown = s.Cooldown,
                    MinRange = s.MinRange,
                    MaxRange = s.MaxRange,
                    AreaShape = s.AreaShape,
                    IsLearned = true,
                    Level = s.Level,
                    Proficiency = s.Proficiency,
                    CanLearn = false
                });
            }

            for (int i = 0; i < _learnable.Count; i++)
            {
                LearnableSkillDto ls = _learnable[i];
                _merged.Add(new CodexItem
                {
                    SkillId = ls.SkillId,
                    Name = ls.Name,
                    Description = ls.Description,
                    Rank = ls.Rank,
                    SkillType = ls.SkillType,
                    Element = ls.Element,
                    ChakraCost = ls.ChakraCost,
                    Cooldown = ls.Cooldown,
                    MinRange = ls.MinRange,
                    MaxRange = ls.MaxRange,
                    AreaShape = ls.AreaShape,
                    IsLearned = false,
                    CanLearn = ls.CanLearn,
                    RequiredBody = ls.RequiredBody,
                    RequiredMind = ls.RequiredMind,
                    RequiredChakraControl = ls.RequiredChakraControl,
                    RequiredBloodlineId = ls.RequiredBloodlineId,
                    RequiresSummonContract = ls.RequiresSummonContract
                });
            }

            if (string.IsNullOrEmpty(_selectedSkillId) && _merged.Count > 0)
            {
                _selectedSkillId = _merged[0].SkillId;
            }
        }

        private void RebuildList()
        {
            if (_listContent == null) return;
            WafuUiFactory.ClearChildren(_listContent);

            List<CodexItem> view = new List<CodexItem>(_merged.Count);
            string q = (_searchQuery ?? string.Empty).Trim();
            for (int i = 0; i < _merged.Count; i++)
            {
                CodexItem item = _merged[i];
                if (!MatchesCategory(item, _filter)) continue;
                if (!string.IsNullOrEmpty(q))
                {
                    bool hit = item.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               item.Element.ToString().IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               item.SkillId.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               SkillTypeLabel(item.SkillType).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                }
                view.Add(item);
            }

            view.Sort(CompareItems);
            _countLabel.text = view.Count + " 项";

            if (view.Count == 0)
            {
                _ui.CreateText(_listContent, "Empty", "没有符合当前筛选条件的忍术。", WafuType.Caption, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleCenter);
                return;
            }

            bool foundSelected = false;
            for (int i = 0; i < view.Count; i++)
            {
                if (view[i].SkillId == _selectedSkillId) foundSelected = true;
            }
            if (!foundSelected)
            {
                _selectedSkillId = view[0].SkillId;
            }

            for (int i = 0; i < view.Count; i++)
            {
                CodexItem item = view[i];
                bool selected = item.SkillId == _selectedSkillId;
                Color elemCol = WafuPalette.GetElementColor(item.Element);
                Color rankCol = WafuPalette.GetRankColor(item.Rank);

                Image row = _ui.CreatePanel(_listContent, "Sk_" + item.SkillId, selected ? WafuPalette.BgElevated : WafuPalette.WithAlpha(WafuPalette.BgSecondary, 0.72f), _ui.RoundedCardSprite, true, true);
                WafuUiFactory.SetLayout(row.gameObject, minH: 50f, prefH: 50f);

                if (selected)
                {
                    Image bar = _ui.CreatePanel(row.transform, "SelBar", WafuPalette.AccentGold, _ui.RoundedPillSprite, true, false);
                    bar.rectTransform.anchorMin = new Vector2(0f, 0.16f);
                    bar.rectTransform.anchorMax = new Vector2(0f, 0.84f);
                    bar.rectTransform.pivot = new Vector2(0f, 0.5f);
                    bar.rectTransform.anchoredPosition = new Vector2(2f, 0f);
                    bar.rectTransform.sizeDelta = new Vector2(3f, 0f);
                    WafuUiFactory.IgnoreLayout(bar.gameObject);
                }

                Button rowBtn = row.gameObject.AddComponent<Button>();
                rowBtn.targetGraphic = row;
                string capturedId = item.SkillId;
                rowBtn.onClick.AddListener(() =>
                {
                    _selectedSkillId = capturedId;
                    RebuildList();
                    RebuildDetailPanel();
                });

                HorizontalLayoutGroup hlg = _ui.AddHorizontalLayout(row.gameObject, 10f, new RectOffset(12, 10, 6, 6), TextAnchor.MiddleLeft, false, false);
                hlg.childForceExpandWidth = false;

                // 元素/术式图标徽章
                Image iconBg = _ui.CreatePanel(row.transform, "IconBg", WafuPalette.WithAlpha(elemCol, 0.16f), _ui.RoundedCardSprite, true, false);
                WafuUiFactory.SetLayout(iconBg.gameObject, minW: 34f, prefW: 34f, minH: 34f, prefH: 34f);
                Image icon = _ui.CreatePanel(iconBg.transform, "Ico", elemCol, _ui.Icons.GetForElement(item.Element), false, false);
                icon.preserveAspect = true;
                WafuUiFactory.StretchFill(icon.rectTransform, 6f, 6f, 6f, 6f);

                // 名称 + 品阶/属性标签
                RectTransform infoCol = _ui.CreateContainer(row.transform, "Info");
                WafuUiFactory.SetLayout(infoCol.gameObject, flexW: 1f);
                _ui.AddVerticalLayout(infoCol.gameObject, 2f);

                RectTransform nameLine = _ui.CreateContainer(infoCol, "NameLine");
                _ui.AddHorizontalLayout(nameLine.gameObject, 6f, null, TextAnchor.MiddleLeft, false, false);
                _ui.CreateBadge(nameLine, item.Rank.ToString(), WafuPalette.WithAlpha(rankCol, 0.22f), rankCol, 10);
                _ui.CreateText(nameLine, "Name", item.Name, WafuType.Label, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);

                if (item.IsLearned)
                {
                    RectTransform profLine = _ui.CreateContainer(infoCol, "Prof");
                    _ui.AddHorizontalLayout(profLine.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
                    _ui.CreateText(profLine, "Lv", "Lv." + item.Level + " · 熟练 " + item.Proficiency + "%", WafuType.Micro, WafuPalette.GoodJade, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                    Image track = _ui.CreatePanel(profLine, "Track", WafuPalette.BgInset, _ui.RoundedPillSprite, true, false);
                    WafuUiFactory.SetLayout(track.gameObject, minW: 60f, flexW: 1f, minH: 4f, prefH: 4f);
                    float r = Mathf.Clamp01(item.Proficiency / 100f);
                    Image fill = _ui.CreatePanel(track.transform, "Fill", WafuPalette.GoodJade, _ui.RoundedPillSprite, true, false);
                    fill.rectTransform.anchorMin = Vector2.zero;
                    fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, r), 1f);
                    fill.rectTransform.offsetMin = Vector2.zero;
                    fill.rectTransform.offsetMax = Vector2.zero;
                }
                else
                {
                    _ui.CreateText(infoCol, "Meta", SkillTypeLabel(item.SkillType) + " · " + ElementLabel(item.Element) + " · CK " + item.ChakraCost, WafuType.Micro, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.MiddleLeft, false);
                }

                // 右侧状态或学习按钮
                if (item.IsLearned)
                {
                    _ui.CreateBadge(row.transform, "已掌握", WafuPalette.GoodJadeDim, WafuPalette.GoodJade, 10);
                }
                else if (item.CanLearn)
                {
                    _ui.CreateButton(row.transform, "Learn", "研习", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                    {
                        if (_hero != null && _dispatch != null)
                        {
                            _dispatch(new LearnNinjaSkillCommand(_hero.Id, capturedId));
                        }
                    }, WafuType.Caption, 28f, 64f, WafuPalette.BorderGold);
                }
                else
                {
                    _ui.CreateBadge(row.transform, "未达标", WafuPalette.BgInset, WafuPalette.TextMuted, 10);
                }
            }
        }

        private void RebuildDetailPanel()
        {
            if (_detailRoot == null) return;
            WafuUiFactory.ClearChildren(_detailRoot);

            CodexItem sel = null;
            for (int i = 0; i < _merged.Count; i++)
            {
                if (_merged[i].SkillId == _selectedSkillId)
                {
                    sel = _merged[i];
                    break;
                }
            }

            if (sel == null)
            {
                _ui.CreateText(_detailRoot, "None", "选择任意忍术以查看战术详情与学习条件。", WafuType.Caption, WafuPalette.TextMuted);
                return;
            }

            Color elemCol = WafuPalette.GetElementColor(sel.Element);
            Color rankCol = WafuPalette.GetRankColor(sel.Rank);

            // 顶行：名称 + 徽章 + 操作按钮
            RectTransform head = _ui.CreateContainer(_detailRoot, "Head");
            _ui.AddHorizontalLayout(head.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
            _ui.CreateIcon(head, _ui.Icons.GetForSkillType(sel.SkillType), elemCol, 20f);
            Text nameT = _ui.CreateText(head, "Name", sel.Name, WafuType.H3, WafuPalette.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, false);
            WafuUiFactory.SetLayout(nameT.gameObject, flexW: 1f);
            _ui.CreateBadge(head, sel.Rank + " 级", WafuPalette.WithAlpha(rankCol, 0.22f), rankCol, 11);
            _ui.CreateBadge(head, SkillTypeLabel(sel.SkillType), WafuPalette.BgElevated, WafuPalette.TextSecondary, 11);
            _ui.CreateBadge(head, ElementLabel(sel.Element), WafuPalette.WithAlpha(elemCol, 0.16f), elemCol, 11);

            // 战术参数行
            string rangeStr = sel.MinRange > 0 ? sel.MinRange + "~" + sel.MaxRange : sel.MaxRange.ToString();
            _ui.CreateText(_detailRoot, "Specs",
                "查克拉消耗 <color=#E5E8ED>" + sel.ChakraCost + "</color>   ·   冷却 <color=#E5E8ED>" + sel.Cooldown + " 回合</color>   ·   射程 <color=#E5E8ED>" + rangeStr + " 格</color>   ·   范围 <color=#C5A56A>" + AreaLabel(sel.AreaShape) + "</color>",
                WafuType.Caption, WafuPalette.TextSecondary);

            // 完整描述
            string desc = string.IsNullOrEmpty(sel.Description) ? "源自忍界古卷的秘传术式，配合属性亲和可发挥更强威力。" : sel.Description;
            _ui.CreateText(_detailRoot, "Desc", desc, WafuType.Caption, WafuPalette.TextMuted, FontStyle.Normal, TextAnchor.UpperLeft, true);

            // 底部门槛 / 进度
            RectTransform foot = _ui.CreateContainer(_detailRoot, "Foot");
            _ui.AddHorizontalLayout(foot.gameObject, 8f, null, TextAnchor.MiddleLeft, false, false);
            if (sel.IsLearned)
            {
                _ui.CreateText(foot, "State", "当前修习等级 <color=#49A68A>Lv." + sel.Level + "</color> · 熟练度 <color=#49A68A>" + sel.Proficiency + "%</color>", WafuType.Caption, WafuPalette.TextSecondary);
            }
            else
            {
                List<string> reqs = new List<string>();
                if (sel.RequiredBody > 0) reqs.Add("体魄≥" + sel.RequiredBody);
                if (sel.RequiredMind > 0) reqs.Add("精神≥" + sel.RequiredMind);
                if (sel.RequiredChakraControl > 0) reqs.Add("控制≥" + sel.RequiredChakraControl);
                if (!string.IsNullOrEmpty(sel.RequiredBloodlineId)) reqs.Add("需觉醒血继:" + sel.RequiredBloodlineId);
                if (sel.RequiresSummonContract) reqs.Add("需缔结通灵契约");
                string reqStr = reqs.Count > 0 ? "门槛: " + string.Join(" / ", reqs) : "无特殊前置门槛";
                Text rt = _ui.CreateText(foot, "Reqs", reqStr, WafuType.Micro, sel.CanLearn ? WafuPalette.GoodJade : WafuPalette.WarnAmber, FontStyle.Normal, TextAnchor.MiddleLeft, true);
                WafuUiFactory.SetLayout(rt.gameObject, flexW: 1f);
                if (sel.CanLearn)
                {
                    string capturedId = sel.SkillId;
                    _ui.CreateButton(foot, "LearnNow", "立即研习", WafuPalette.AccentVermilion, WafuPalette.TextPrimary, () =>
                    {
                        if (_hero != null && _dispatch != null)
                        {
                            _dispatch(new LearnNinjaSkillCommand(_hero.Id, capturedId));
                        }
                    }, WafuType.Caption, 28f, 88f, WafuPalette.BorderGold);
                }
            }
        }

        private int CompareItems(CodexItem a, CodexItem b)
        {
            switch (_sort)
            {
                case SkillSortMode.Learnability:
                {
                    int sa = a.IsLearned ? 0 : (a.CanLearn ? 1 : 2);
                    int sb = b.IsLearned ? 0 : (b.CanLearn ? 1 : 2);
                    int cmp = sa.CompareTo(sb);
                    if (cmp != 0) return cmp;
                    cmp = b.Rank.CompareTo(a.Rank);
                    return cmp != 0 ? cmp : string.CompareOrdinal(a.SkillId, b.SkillId);
                }
                case SkillSortMode.NameAsc:
                    return string.CompareOrdinal(a.Name, b.Name);
                case SkillSortMode.RankDesc:
                default:
                {
                    int cmp = b.Rank.CompareTo(a.Rank);
                    if (cmp != 0) return cmp;
                    if (a.IsLearned != b.IsLearned) return a.IsLearned ? -1 : 1;
                    return string.CompareOrdinal(a.SkillId, b.SkillId);
                }
            }
        }

        private static bool MatchesCategory(CodexItem item, SkillCategoryFilter filter)
        {
            switch (filter)
            {
                case SkillCategoryFilter.Ninjutsu: return item.SkillType == SkillType.Ninjutsu;
                case SkillCategoryFilter.Taijutsu: return item.SkillType == SkillType.Taijutsu || item.SkillType == SkillType.BasicAttack;
                case SkillCategoryFilter.Genjutsu: return item.SkillType == SkillType.Genjutsu;
                case SkillCategoryFilter.Special: return item.SkillType == SkillType.Medical || item.SkillType == SkillType.Tactical || !string.IsNullOrEmpty(item.RequiredBloodlineId) || item.RequiresSummonContract;
                default: return true;
            }
        }

        private static string SkillTypeLabel(SkillType type)
        {
            switch (type)
            {
                case SkillType.BasicAttack: return "基础";
                case SkillType.Taijutsu: return "体术";
                case SkillType.Ninjutsu: return "忍术";
                case SkillType.Genjutsu: return "幻术";
                case SkillType.Medical: return "医疗";
                case SkillType.Tactical: return "战术";
                default: return "秘术";
            }
        }

        private static string ElementLabel(ChakraElement elem)
        {
            switch (elem)
            {
                case ChakraElement.Flame: return "炎";
                case ChakraElement.Gale: return "岚";
                case ChakraElement.Thunder: return "霆";
                case ChakraElement.Earth: return "岩";
                case ChakraElement.Tide: return "潮";
                default: return "无属性";
            }
        }

        private static string AreaLabel(AreaShape shape)
        {
            switch (shape)
            {
                case AreaShape.Self: return "自身";
                case AreaShape.Line: return "直线";
                case AreaShape.Cross: return "十字";
                case AreaShape.Circle: return "圆形";
                case AreaShape.Cone: return "扇形";
                default: return "单体";
            }
        }
    }
}
