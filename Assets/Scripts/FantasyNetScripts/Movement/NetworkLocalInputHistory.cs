#if FANTASY_UNITY
using System.Collections.Generic;

/// <summary>
/// 一条已经由客户端发送过的本地移动输入。
/// 目前它只用于记录和确认，不直接改变 ECS 玩家位置；后续回滚阶段会用同一份数据重放输入。
/// </summary>
public readonly struct NetworkLocalInputSample
{
    /// <summary>
    /// 创建一条本地输入记录。
    /// </summary>
    /// <param name="inputTick">客户端为这次输入分配的递增序号。</param>
    /// <param name="moveX">游戏世界 X 方向的移动意图。</param>
    /// <param name="moveZ">游戏世界 Z 方向的移动意图；协议字段名为 MoveZ。</param>
    public NetworkLocalInputSample(long inputTick, float moveX, float moveZ)
    {
        InputTick = inputTick;
        MoveX = moveX;
        MoveZ = moveZ;
    }

    /// <summary>客户端为这条输入分配的序号。</summary>
    public long InputTick { get; }

    /// <summary>输入的世界 X 方向分量。</summary>
    public float MoveX { get; }

    /// <summary>输入的世界 Z 方向分量。</summary>
    public float MoveZ { get; }
}

/// <summary>
/// 保存本地玩家最近发送、但服务端尚未确认的输入。
/// 这是网络层的普通 C# 状态，不放进 ECS，因为它需要和 Fantasy Session 的发送/接收生命周期绑定。
/// </summary>
public sealed class NetworkLocalInputHistory
{
    /// <summary>
    /// 暂存输入的最大数量。正常 30Hz 发送时约可覆盖 4 秒以上的网络延迟。
    /// 当前阶段溢出时只丢弃最旧的诊断记录，不会修改本地玩家位置。
    /// </summary>
    private const int MaximumPendingInputCount = 128;

    private readonly Queue<NetworkLocalInputSample> pendingInputs = new();
    private long lastRecordedInputTick = -1;
    private long lastConfirmedInputTick = -1;

    /// <summary>当前缓存中还没有被服务端确认的输入数量。</summary>
    public int PendingCount => pendingInputs.Count;

    /// <summary>服务端快照确认到的最后输入序号；尚未收到确认时为 -1。</summary>
    public long LastConfirmedInputTick => lastConfirmedInputTick;

    /// <summary>
    /// 清空当前房间的输入历史。
    /// RoomPlayerId 变化后，旧房间的输入不能拿到新房间重放。
    /// </summary>
    public void Reset()
    {
        pendingInputs.Clear();
        lastRecordedInputTick = -1;
        lastConfirmedInputTick = -1;
    }

    /// <summary>结算时丢弃旧方向，保留序号和确认号，避免恢复后重放或复用旧输入。</summary>
    public void DiscardPendingInputs() => pendingInputs.Clear();

    /// <summary>
    /// 保存一条刚发送的本地输入。
    /// 输入序号必须严格递增；重复或倒退的序号不会再次进入缓存。
    /// </summary>
    /// <param name="inputTick">本次发送的输入序号。</param>
    /// <param name="moveX">移动 X 分量。</param>
    /// <param name="moveZ">移动 Z 分量。</param>
    /// <returns>输入确实加入缓存时返回 true。</returns>
    public bool TryRecord(long inputTick, float moveX, float moveZ)
    {
      //输入序号必须严格递增 重复或倒退的序号不会再次进入缓存
        if (inputTick <= lastRecordedInputTick)
        {
            return false;
        }
        //加入输入队列 用于后续回滚重放
        pendingInputs.Enqueue(new NetworkLocalInputSample(inputTick, moveX, moveZ));
        lastRecordedInputTick = inputTick;
        //如果输入队列溢出 丢弃最旧的输入
        while (pendingInputs.Count > MaximumPendingInputCount)
        {
            pendingInputs.Dequeue();
        }

        return true;
    }

    /// <summary>
    /// 根据服务端确认号删除已经确认的输入。
    /// 当前服务端只保存最新输入，因此这里仅完成“确认观察”，不把每个输入都假设成已逐条执行。
    /// </summary>
    /// <param name="confirmedInputTick">服务端快照中的 LastProcessedInputTick。</param>
    /// <returns>本次从缓存中移除的输入数量。</returns>
    public int ConfirmThrough(long confirmedInputTick)
    {
        if (confirmedInputTick < 0 || confirmedInputTick <= lastConfirmedInputTick)
        {
            return 0;
        }

        lastConfirmedInputTick = confirmedInputTick;
        var removedCount = 0;

        while (pendingInputs.Count > 0 &&
               pendingInputs.Peek().InputTick <= confirmedInputTick)
        {
            pendingInputs.Dequeue();
            removedCount++;
        }

        return removedCount;
    }

    /// <summary>
    /// 将当前尚未确认的输入按发送顺序复制给 ECS Bridge。
    /// Bridge 复制的是纯值结构，ECS 系统不会直接接触 Queue 或 Fantasy Session。
    /// </summary>
    /// <param name="target">用于接收输入副本的普通 C# 列表。</param>
    public void CopyPendingInputs(List<NetworkLocalInputSample> target)
    {
        target.Clear();
        foreach (var input in pendingInputs)
        {
            target.Add(input);
        }
    }
}
#endif
