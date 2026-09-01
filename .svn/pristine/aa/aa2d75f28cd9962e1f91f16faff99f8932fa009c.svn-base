#if FANTASY_UNITY
using System;
using System.Collections.Generic;

/// <summary>服务端发送的一张商店卡纯值快照。</summary>
public sealed class NetworkShopOptionSnapshot
{
    public string CardId { get; }
    public int EffectType { get; }
    public int Price { get; }
    public bool IsLocked { get; }

    /// <summary>创建一份不持有 Fantasy 对象池消息的商店卡副本。</summary>
    public NetworkShopOptionSnapshot(string cardId, int effectType, int price, bool isLocked = false)
    {
        CardId = cardId ?? string.Empty;
        EffectType = effectType;
        Price = price;
        IsLocked = isLocked;
    }
}

/// <summary>当前客户端自己的联机商店状态。</summary>
public sealed class NetworkShopSnapshot
{
    public long RoomId { get; }
    public int WaveNumber { get; }
    public bool IsOpen { get; }
    public bool IsReady { get; }
    public int Gold { get; }
    public int RefreshCost { get; }
    public int RefreshCount { get; }
    public int ReadyPlayers { get; }
    public int TotalPlayers { get; }
    public IReadOnlyList<NetworkShopOptionSnapshot> Options { get; }

    /// <summary>创建服务端商店快照。</summary>
    public NetworkShopSnapshot(long roomId, int waveNumber, bool isOpen, bool isReady, int gold,
        int refreshCost, int refreshCount, int readyPlayers, int totalPlayers,
        IReadOnlyList<NetworkShopOptionSnapshot> options)
    {
        RoomId = roomId;
        WaveNumber = waveNumber;
        IsOpen = isOpen;
        IsReady = isReady;
        Gold = gold;
        RefreshCost = Math.Max(1, refreshCost);
        RefreshCount = Math.Max(0, refreshCount);
        ReadyPlayers = readyPlayers;
        TotalPlayers = totalPlayers;
        Options = options ?? new List<NetworkShopOptionSnapshot>();
    }
}
#endif
