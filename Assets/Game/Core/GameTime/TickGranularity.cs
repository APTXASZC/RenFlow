namespace Nindoryu.Core.GameTime
{
    /// <summary>
    /// 模拟 Tick 调度粒度。
    /// </summary>
    public enum TickGranularity
    {
        Daily = 1,
        Monthly = 2,
        Yearly = 3
    }

    /// <summary>
    /// 分层时间调度监听器接口。
    /// </summary>
    public interface ITickListener
    {
        /// <summary>
        /// 同一粒度内的确定性执行优先级（数值越小越先执行）。
        /// </summary>
        int Order { get; }

        TickGranularity Granularity { get; }

        void OnTick(GameDate currentDate);
    }
}
