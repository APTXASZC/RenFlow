using System;
using System.Collections.Generic;
using Nindoryu.Application.Presentation;
using UnityEngine;

namespace Nindoryu.Presentation.Battle
{
    /// <summary>
    /// Unity 战棋演出队列桥接器：按固定时间间隔消费纯 C# BattlePresentationCue，解耦逻辑帧与动画/特效播放。
    /// </summary>
    public sealed class UnityBattlePresentationBridge : MonoBehaviour, IBattlePresentationSink
    {
        [SerializeField] private float cueIntervalSeconds = 0.2f;

        public event Action<BattlePresentationCue> CuePlayed;

        private readonly Queue<BattlePresentationCue> _pendingCues = new Queue<BattlePresentationCue>();
        private float _cooldown;

        public int PendingCueCount => _pendingCues.Count;

        public void OnCue(BattlePresentationCue cue)
        {
            if (cue == null) return;
            _pendingCues.Enqueue(cue);
        }

        public void ClearQueue()
        {
            _pendingCues.Clear();
            _cooldown = 0f;
        }

        private void Update()
        {
            if (_pendingCues.Count == 0)
            {
                return;
            }

            _cooldown -= Time.deltaTime;
            if (_cooldown > 0f)
            {
                return;
            }

            BattlePresentationCue next = _pendingCues.Dequeue();
            _cooldown = Mathf.Max(0.02f, cueIntervalSeconds);
            CuePlayed?.Invoke(next);
        }
    }
}
