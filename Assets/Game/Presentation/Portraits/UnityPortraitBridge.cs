using System;
using System.Collections.Generic;
using Nindoryu.Application.Presentation;
using UnityEngine;

namespace Nindoryu.Presentation.Portraits
{
    /// <summary>
    /// Unity 纸娃娃立绘装配桥接模板：接收确定性 PortraitAppearanceDescriptor 并输出槽位映射事件。
    /// 零硬编码美术路径，可直接对接 Addressables 或 Sprite Atlas 解析器。
    /// </summary>
    public sealed class UnityPortraitBridge : MonoBehaviour
    {
        public event Action<PortraitAppearanceDescriptor> AppearanceApplied;

        public PortraitAppearanceDescriptor CurrentAppearance { get; private set; }
        public IReadOnlyDictionary<string, string> SlotBindings => _slotBindings;

        private readonly Dictionary<string, string> _slotBindings = new Dictionary<string, string>(StringComparer.Ordinal);

        public void Apply(PortraitAppearanceDescriptor descriptor)
        {
            if (descriptor == null)
            {
                return;
            }

            CurrentAppearance = descriptor;
            _slotBindings.Clear();
            _slotBindings["Body"] = descriptor.BodyBuildTag;
            _slotBindings["Hair"] = "hair_" + descriptor.HairStyleIndex + ":" + descriptor.HairColorHex;
            _slotBindings["Eye"] = descriptor.EyeStyleTag;
            _slotBindings["Outfit"] = descriptor.OutfitTag;
            _slotBindings["Headband"] = descriptor.HeadbandTag;
            _slotBindings["Aura"] = descriptor.AuraEffectTag;
            _slotBindings["BloodlineCrest"] = descriptor.BloodlineCrestId ?? string.Empty;
            _slotBindings["SummonBadge"] = descriptor.SummonBadgeId ?? string.Empty;

            AppearanceApplied?.Invoke(descriptor);
        }
    }
}
