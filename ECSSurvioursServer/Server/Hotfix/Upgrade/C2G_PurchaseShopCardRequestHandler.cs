using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>处理客户端购买商店卡请求。</summary>
public sealed class C2G_PurchaseShopCardRequestHandler
    : MessageRPC<C2G_PurchaseShopCardRequest, G2C_PurchaseShopCardResponse>
{
    /// <summary>由服务端校验金币和卡牌，再返回购买后的权威属性。</summary>
    protected override async FTask Run(Session session, C2G_PurchaseShopCardRequest request,
        G2C_PurchaseShopCardResponse response, Action reply)
    {
        var manager = session.Scene.GetComponent<RoomManagerComponent>();
        uint errorCode = 0;
        if (manager == null || !ShopSettlementHelper.TryPurchase(manager, session, request.CardId,
                out var room, out var player, out var card, out errorCode))
        {
            response.ErrorCode = errorCode == 0 ? RoomErrorCode.NotInRoom : errorCode;
            Log.Warning($"[Shop] Purchase rejected: SessionId={session.Id}, CardId={request.CardId}, ErrorCode={response.ErrorCode}");
            reply();
            await FTask.CompletedTask;
            return;
        }

        response.CardId = card.CardId;
        response.Gold = player.Gold;
        response.MaxHp = player.MaxHp;
        response.CurrentHp = player.CurrentHp;
        response.MoveSpeed = player.MoveSpeed;
        response.PickupRange = player.PickupRange;
        response.PickupSpeed = player.PickupSpeed;
        foreach (var item in player.Weapons)
        {
            var state = WeaponRuntimeState.Create();
            state.WeaponId = item.WeaponId;
            state.Level = item.Level;
            state.AttackDamage = item.AttackDamage;
            state.Cooldown = item.Cooldown;
            state.DetectionSize = item.DetectionSize;
            state.BulletMoveSpeed = item.BulletMoveSpeed;
            state.RotationSpeed = item.RotationSpeed;
            state.OrbitDistance = item.OrbitDistance;
            state.OrbitCount = item.OrbitCount;
            state.AttackRange = item.AttackRange;
            response.Weapons.Add(state);
        }
        reply();
        Log.Info($"[Shop] Purchased: RoomId={room.Id}, RoomPlayerId={player.Id}, CardId={card.CardId}, Gold={player.Gold}");
        await FTask.CompletedTask;
    }
}
