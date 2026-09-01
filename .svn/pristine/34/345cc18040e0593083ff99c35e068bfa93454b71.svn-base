#if FANTASY_UNITY
using System;
using System.Collections.Generic;

/// <summary>服务端发送的一张属性卡纯值快照。</summary>
public sealed class NetworkUpgradeOptionSnapshot
{
    public string CardId { get; }
    public int EffectType { get; }
    public int AttributeType { get; }
    public float AttributeValue { get; }

    /// <summary>创建一份不会持有 Fantasy 对象池消息的属性卡副本。</summary>
    public NetworkUpgradeOptionSnapshot(string cardId, int effectType, int attributeType, float attributeValue)
    {
        CardId = cardId ?? string.Empty;
        EffectType = effectType;
        AttributeType = attributeType;
        AttributeValue = attributeValue;
    }
}

/// <summary>当前客户端自己的联机属性结算状态。</summary>
public sealed class NetworkUpgradeSnapshot
{
    public long RoomId { get; }
    public int WaveNumber { get; }
    public bool IsOpen { get; }
    public int ReadyPlayers { get; }
    public int TotalPlayers { get; }
    public int Gold { get; }
    public int RefreshCost { get; }
    public int RefreshCount { get; }
    public IReadOnlyList<NetworkUpgradeOptionSnapshot> Options { get; }

    /// <summary>创建服务端属性结算快照。</summary>
    public NetworkUpgradeSnapshot(long roomId, int waveNumber, bool isOpen,
        int readyPlayers, int totalPlayers, int gold, int refreshCost, int refreshCount,
        IReadOnlyList<NetworkUpgradeOptionSnapshot> options)
    {
        RoomId = roomId;
        WaveNumber = waveNumber;
        IsOpen = isOpen;
        ReadyPlayers = readyPlayers;
        TotalPlayers = totalPlayers;
        Gold = Math.Max(0, gold);
        RefreshCost = Math.Max(1, refreshCost);
        RefreshCount = Math.Max(0, refreshCount);
        Options = options ?? new List<NetworkUpgradeOptionSnapshot>();
    }
}
#endif
