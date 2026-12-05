using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;

// 每种武器处理器都负责自己的解锁、升级和描述数据。
public interface IWeaponCardEffectHandler
{
    bool Apply(Entity playerEntity, UpgradeCardOption card, ref SystemState state);
    bool HasWeapon(Entity playerEntity, EntityManager entityManager);
    bool TryGetUpgradeDescriptionValues(
        Entity playerEntity,
        UpgradeCardOption card,
        EntityManager entityManager,
        out Dictionary<string, object> values);
}

// 根据 WeaponId 找到对应的武器处理器。
public static class WeaponCardEffectRegistry
{
    private static readonly Dictionary<string, IWeaponCardEffectHandler> Handlers =
        new Dictionary<string, IWeaponCardEffectHandler>
        {
            { WeaponIds.ShotgunWeapon, new ShotgunWeaponCardEffectHandler() },
            { WeaponIds.StraightBulletWeapon, new StraightBulletWeaponCardEffectHandler() },
            { WeaponIds.CircleBulletWeapon, new CircleBulletWeaponCardEffectHandler() },
            { WeaponIds.AreaBulletWeapon, new AreaBulletWeaponCardEffectHandler() },
        };

    public static bool TryApply(
        Entity playerEntity,
        UpgradeCardOption card,
        ref SystemState state)
    {
        var weaponId = card.WeaponId.ToString();
        if (string.IsNullOrWhiteSpace(weaponId))
        {
            Debug.LogWarning("武器卡缺少 WeaponId，跳过本次效果。");
            return false;
        }

        if (!Handlers.TryGetValue(weaponId, out var handler))
        {
            Debug.LogWarning($"暂不支持武器类型 {weaponId}，跳过本次效果。");
            return false;
        }

        return handler.Apply(playerEntity, card, ref state);
    }

    public static bool HasWeapon(
        Entity playerEntity,
        string weaponId,
        EntityManager entityManager)
    {
        if (string.IsNullOrWhiteSpace(weaponId) ||
            !Handlers.TryGetValue(weaponId, out var handler))
        {
            return false;
        }

        return handler.HasWeapon(playerEntity, entityManager);
    }

    public static bool TryGetUpgradeDescriptionValues(
        Entity playerEntity,
        UpgradeCardOption card,
        EntityManager entityManager,
        out Dictionary<string, object> values)
    {
        values = null;
        var weaponId = card.WeaponId.ToString();
        if (string.IsNullOrWhiteSpace(weaponId) ||
            !Handlers.TryGetValue(weaponId, out var handler))
        {
            return false;
        }

        return handler.TryGetUpgradeDescriptionValues(
            playerEntity,
            card,
            entityManager,
            out values);
    }
}

// 处理器基类统一处理“已有则升级、没有则解锁”的流程。
internal abstract class WeaponCardEffectHandler<TWeapon> : IWeaponCardEffectHandler
    where TWeapon : unmanaged, IComponentData
{
    public bool HasWeapon(Entity playerEntity, EntityManager entityManager)
    {
        return entityManager.HasComponent<TWeapon>(playerEntity);
    }

    public bool TryGetUpgradeDescriptionValues(
        Entity playerEntity,
        UpgradeCardOption card,
        EntityManager entityManager,
        out Dictionary<string, object> values)
    {
        values = null;
        if (!entityManager.HasComponent<TWeapon>(playerEntity))
        {
            return false;
        }

        // 读取实体当前值，再复制一份作为升级预览值。
        var currentWeapon = entityManager.GetComponentData<TWeapon>(playerEntity);
        var upgradedWeapon = currentWeapon;
        if (!TryApplyCardUpgrade(ref upgradedWeapon, card, entityManager))
        {
            return false;
        }

        values = new Dictionary<string, object>();
        AddUpgradeDescriptionValues(values, currentWeapon, upgradedWeapon);
        return true;
    }

    public bool Apply(Entity playerEntity, UpgradeCardOption card, ref SystemState state)
    {
        if (state.EntityManager.HasComponent<TWeapon>(playerEntity))
        {
            return UpgradeExistingWeapon(playerEntity, card, ref state);
        }

        return UnlockWeapon(playerEntity, card, ref state);
    }

    private bool UpgradeExistingWeapon(
        Entity playerEntity,
        UpgradeCardOption card,
        ref SystemState state)
    {
        var weapon = state.EntityManager.GetComponentData<TWeapon>(playerEntity);
        if (!TryApplyCardUpgrade(ref weapon, card, state.EntityManager))
        {
            return false;
        }

        state.EntityManager.SetComponentData(playerEntity, weapon);
        EnsureSupportComponents(playerEntity, ref state);
        return true;
    }

    private bool UnlockWeapon(
        Entity playerEntity,
        UpgradeCardOption card,
        ref SystemState state)
    {
        if (!TryCreateWeapon(card, ref state, out var weapon))
        {
            return false;
        }

        state.EntityManager.AddComponentData(playerEntity, weapon);
        EnsureSupportComponents(playerEntity, ref state);
        return true;
    }

    protected abstract bool TryApplyCardUpgrade(
        ref TWeapon weapon,
        UpgradeCardOption card,
        EntityManager entityManager);

    protected static bool TryGetCardConfig<TConfig>(
        UpgradeCardOption card,
        EntityManager entityManager,
        out TConfig config)
        where TConfig : unmanaged, IComponentData
    {
        if (card.CardConfigEntity == Entity.Null ||
            !entityManager.Exists(card.CardConfigEntity) ||
            !entityManager.HasComponent<TConfig>(card.CardConfigEntity))
        {
            config = default;
            return false;
        }

        config = entityManager.GetComponentData<TConfig>(card.CardConfigEntity);
        return true;
    }

    protected abstract void AddUpgradeDescriptionValues(
        Dictionary<string, object> values,
        TWeapon currentWeapon,
        TWeapon upgradedWeapon);

    protected abstract bool TryCreateWeapon(
        UpgradeCardOption card,
        ref SystemState state,
        out TWeapon weapon);

    protected abstract void EnsureSupportComponents(
        Entity playerEntity,
        ref SystemState state);
}

// 直线子弹武器的卡牌处理器。
internal sealed class StraightBulletWeaponCardEffectHandler
    : WeaponCardEffectHandler<StraightBulletWeapon>
{
    protected override bool TryApplyCardUpgrade(
        ref StraightBulletWeapon weapon,
        UpgradeCardOption card,
        EntityManager entityManager)
    {
        if (!TryGetCardConfig<StraightBulletWeaponCardConfig>(
                card,
                entityManager,
                out var cardConfig))
        {
            Debug.LogWarning("直线武器卡缺少对应的卡牌配置 Entity。");
            return false;
        }

        weapon.CoolDownTime = math.max(
            0f,
            weapon.CoolDownTime - cardConfig.CooldownReduction);
        weapon.DetectionSize = math.max(
            float3.zero,
            weapon.DetectionSize + new float3(cardConfig.DetectionSizeBonus));
        weapon.BulletMoveSpeed = math.max(
            0f,
            weapon.BulletMoveSpeed + cardConfig.BulletMoveSpeedBonus);
        weapon.BulletAttackDamage = math.max(
            0,
            weapon.BulletAttackDamage + cardConfig.BulletAttackDamageBonus);
        return true;
    }

    protected override void AddUpgradeDescriptionValues(
        Dictionary<string, object> values,
        StraightBulletWeapon currentWeapon,
        StraightBulletWeapon upgradedWeapon)
    {
        values["WeaponAttackDamageOld"] = currentWeapon.BulletAttackDamage;
        values["WeaponAttackDamageNew"] = upgradedWeapon.BulletAttackDamage;
        values["WeaponBulletSpeedOld"] = currentWeapon.BulletMoveSpeed;
        values["WeaponBulletSpeedNew"] = upgradedWeapon.BulletMoveSpeed;
        values["WeaponCooldownOld"] = currentWeapon.CoolDownTime;
        values["WeaponCooldownNew"] = upgradedWeapon.CoolDownTime;
        values["WeaponDetectionSizeOld"] = currentWeapon.DetectionSize.x;
        values["WeaponDetectionSizeNew"] = upgradedWeapon.DetectionSize.x;
    }

    protected override bool TryCreateWeapon(
        UpgradeCardOption card,
        ref SystemState state,
        out StraightBulletWeapon weapon)
    {
        weapon = default;
        var weaponId = card.WeaponId.ToString();
        if (!TryGetCardConfig<StraightBulletWeaponCardConfig>(
                card,
                state.EntityManager,
                out var cardConfig) ||
            !state.EntityManager.HasComponent<WeaponCardConfig>(card.CardConfigEntity))
        {
            Debug.LogWarning($"武器卡 {weaponId} 缺少直线武器卡牌配置。");
            return false;
        }

        var weaponCommonConfig = state.EntityManager.GetComponentData<WeaponCardConfig>(card.CardConfigEntity);

        if (weaponCommonConfig.WeaponBulletPrefab == Entity.Null)
        {
            Debug.LogWarning($"武器卡 {weaponId} 缺少子弹预制体。");
            return false;
        }

        if (!state.EntityManager.Exists(weaponCommonConfig.WeaponBulletPrefab) ||
            !state.EntityManager.HasComponent<StraightBulletData>(weaponCommonConfig.WeaponBulletPrefab))
        {
            Debug.LogWarning($"武器卡 {weaponId} 的预制体缺少 StraightBulletData。");
            return false;
        }

        var enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer < 0)
        {
            Debug.LogWarning("项目中没有配置 Enemy Layer。");
            return false;
        }

        weapon = WeaponRuntimeUtility.Straight(new Unity.Collections.FixedString64Bytes(weaponId),
            weaponCommonConfig.WeaponBulletPrefab, math.max(0f, cardConfig.BaseCooldown),
            math.max(float3.zero, new float3(cardConfig.BaseDetectionSize)),
            math.max(0f, cardConfig.BaseMoveSpeed), math.max(0, cardConfig.BaseAttackDamage));

        return true;
    }

    protected override void EnsureSupportComponents(Entity playerEntity, ref SystemState state)
    {
        WeaponRuntimeUtility.EnsureSupport(state.EntityManager, playerEntity, PlayerWeaponOptionType.Straight);
    }
}

// 环绕武器的卡牌处理器。
internal sealed class CircleBulletWeaponCardEffectHandler
    : WeaponCardEffectHandler<CircleBulletWeapon>
{
    protected override bool TryApplyCardUpgrade(
        ref CircleBulletWeapon weapon,
        UpgradeCardOption card,
        EntityManager entityManager)
    {
        if (!TryGetCardConfig<CircleBulletWeaponCardConfig>(
                card,
                entityManager,
                out var cardConfig))
        {
            Debug.LogWarning("环绕武器卡缺少对应的卡牌配置 Entity。");
            return false;
        }

        weapon.AttackDamage = math.max(
            0,
            weapon.AttackDamage + cardConfig.AttackDamageBonus);
        weapon.RotationSpeed = math.max(
            0f,
            weapon.RotationSpeed + cardConfig.RotationSpeedBonus);
        weapon.OrbitCount = math.max(
            1,
            weapon.OrbitCount + cardConfig.OrbitCountBonus);
        return true;
    }

    protected override void AddUpgradeDescriptionValues(
        Dictionary<string, object> values,
        CircleBulletWeapon currentWeapon,
        CircleBulletWeapon upgradedWeapon)
    {
        values["WeaponAttackDamageOld"] = currentWeapon.AttackDamage;
        values["WeaponAttackDamageNew"] = upgradedWeapon.AttackDamage;
        values["WeaponRotationSpeedOld"] = currentWeapon.RotationSpeed;
        values["WeaponRotationSpeedNew"] = upgradedWeapon.RotationSpeed;
        values["WeaponOrbitDistanceOld"] = currentWeapon.OrbitDistance;
        values["WeaponOrbitDistanceNew"] = upgradedWeapon.OrbitDistance;
        values["WeaponOrbitCountOld"] = currentWeapon.OrbitCount;
        values["WeaponOrbitCountNew"] = upgradedWeapon.OrbitCount;
    }

    protected override bool TryCreateWeapon(
        UpgradeCardOption card,
        ref SystemState state,
        out CircleBulletWeapon weapon)
    {
        weapon = default;
        var weaponId = card.WeaponId.ToString();
        if (!TryGetCardConfig<CircleBulletWeaponCardConfig>(
                card,
                state.EntityManager,
                out var cardConfig) ||
            !state.EntityManager.HasComponent<WeaponCardConfig>(card.CardConfigEntity))
        {
            Debug.LogWarning($"武器卡 {weaponId} 缺少环绕武器卡牌配置。");
            return false;
        }

        var weaponCommonConfig = state.EntityManager.GetComponentData<WeaponCardConfig>(card.CardConfigEntity);

        if (weaponCommonConfig.WeaponBulletPrefab == Entity.Null ||
            !state.EntityManager.Exists(weaponCommonConfig.WeaponBulletPrefab))
        {
            Debug.LogWarning($"武器卡 {weaponId} 缺少 CircleBullet 预制体实体。");
            return false;
        }

        var entityManager = state.EntityManager;
        if (!entityManager.HasComponent<CircleBulletData>(weaponCommonConfig.WeaponBulletPrefab) ||
            !entityManager.HasComponent<CircleBulletOrbit>(weaponCommonConfig.WeaponBulletPrefab) ||
            !entityManager.HasBuffer<CircleBulletTargetCooldown>(weaponCommonConfig.WeaponBulletPrefab))
        {
            Debug.LogWarning($"武器卡 {weaponId} 的预制体缺少 CircleBullet Authoring 数据。");
            return false;
        }

        weapon = WeaponRuntimeUtility.Circle(new Unity.Collections.FixedString64Bytes(weaponId),
            weaponCommonConfig.WeaponBulletPrefab, math.max(0, cardConfig.BaseAttackDamage),
            math.max(0f, cardConfig.BaseRotationSpeed), math.max(0f, cardConfig.BaseOrbitDistance),
            math.max(1, cardConfig.BaseOrbitCount));

        return true;
    }

    protected override void EnsureSupportComponents(Entity playerEntity, ref SystemState state)
    {
        WeaponRuntimeUtility.EnsureSupport(state.EntityManager, playerEntity, PlayerWeaponOptionType.Circle);
    }
}

// 领域武器卡牌处理器，负责领域武器的解锁、升级和描述预览。
internal sealed class AreaBulletWeaponCardEffectHandler
    : WeaponCardEffectHandler<AreaBulletWeapon>
{
    protected override bool TryApplyCardUpgrade(
        ref AreaBulletWeapon weapon,
        UpgradeCardOption card,
        EntityManager entityManager)
    {
        if (!TryGetCardConfig<AreaBulletWeaponCardConfig>(
                card,
                entityManager,
                out var cardConfig))
        {
            Debug.LogWarning("领域武器卡缺少对应的卡牌配置 Entity。");
            return false;
        }

        weapon.AttackDamage = math.max(
            0,
            weapon.AttackDamage + cardConfig.AttackDamageBonus);
        weapon.AttackCooldown = math.max(
            0.01f,
            weapon.AttackCooldown - cardConfig.CooldownReduction);
        weapon.AttackRange = math.max(
            0f,
            weapon.AttackRange + cardConfig.RangeBonus);
        return true;
    }

    protected override void AddUpgradeDescriptionValues(
        Dictionary<string, object> values,
        AreaBulletWeapon currentWeapon,
        AreaBulletWeapon upgradedWeapon)
    {
        values["WeaponAttackDamageOld"] = currentWeapon.AttackDamage;
        values["WeaponAttackDamageNew"] = upgradedWeapon.AttackDamage;
        values["WeaponAttackCooldownOld"] = currentWeapon.AttackCooldown;
        values["WeaponAttackCooldownNew"] = upgradedWeapon.AttackCooldown;
        values["WeaponAttackRangeOld"] = currentWeapon.AttackRange;
        values["WeaponAttackRangeNew"] = upgradedWeapon.AttackRange;
    }

    protected override bool TryCreateWeapon(
        UpgradeCardOption card,
        ref SystemState state,
        out AreaBulletWeapon weapon)
    {
        weapon = default;
        var weaponId = card.WeaponId.ToString();
        if (!TryGetCardConfig<AreaBulletWeaponCardConfig>(
                card,
                state.EntityManager,
                out var cardConfig) ||
            !state.EntityManager.HasComponent<WeaponCardConfig>(card.CardConfigEntity))
        {
            Debug.LogWarning($"武器卡 {weaponId} 缺少领域武器卡牌配置。");
            return false;
        }

        var weaponCommonConfig =
            state.EntityManager.GetComponentData<WeaponCardConfig>(
                card.CardConfigEntity);

        if (weaponCommonConfig.WeaponBulletPrefab == Entity.Null ||
            !state.EntityManager.Exists(weaponCommonConfig.WeaponBulletPrefab))
        {
            Debug.LogWarning($"武器卡 {weaponId} 的预制体缺少 AreaBulletAuthoring 数据。");
            return false;
        }

        var enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer < 0)
        {
            Debug.LogWarning("项目中没有配置 Enemy Layer。");
            return false;
        }

        weapon = WeaponRuntimeUtility.Area(new Unity.Collections.FixedString64Bytes(weaponId),
            weaponCommonConfig.WeaponBulletPrefab, math.max(0, cardConfig.BaseAttackDamage),
            math.max(0.01f, cardConfig.BaseCooldown), math.max(0f, cardConfig.BaseRange));

        return true;
    }

    protected override void EnsureSupportComponents(Entity playerEntity, ref SystemState state)
    {
        WeaponRuntimeUtility.EnsureSupport(state.EntityManager, playerEntity, PlayerWeaponOptionType.Area);
    }
}

internal sealed class ShotgunWeaponCardEffectHandler
    : WeaponCardEffectHandler<ShotgunWeapon>
{
    protected override bool TryApplyCardUpgrade(
        ref ShotgunWeapon weapon,
        UpgradeCardOption card,
        EntityManager entityManager)
    {
        if (!TryGetCardConfig<ShotgunWeaponCardConfig>(
                card,
                entityManager,
                out var cardConfig))
        {
            Debug.LogWarning("霰弹枪武器卡缺少对应的卡牌配置 Entity。");
            return false;
        }

        weapon.CoolDownTime = math.max(
            ShotgunPattern.MinimumCooldown,
            weapon.CoolDownTime - cardConfig.CooldownReduction);
        weapon.DetectionSize = math.max(
            float3.zero,
            weapon.DetectionSize + new float3(cardConfig.DetectionSizeBonus));
        weapon.BulletMoveSpeed = math.max(
            0f,
            weapon.BulletMoveSpeed + cardConfig.BulletMoveSpeedBonus);
        weapon.BulletAttackDamage = math.max(
            0,
            weapon.BulletAttackDamage + cardConfig.BulletAttackDamageBonus);
        return true;
    }

    protected override void AddUpgradeDescriptionValues(
        Dictionary<string, object> values,
        ShotgunWeapon currentWeapon,
        ShotgunWeapon upgradedWeapon)
    {
        values["WeaponAttackDamageOld"] = currentWeapon.BulletAttackDamage;
        values["WeaponAttackDamageNew"] = upgradedWeapon.BulletAttackDamage;
        values["WeaponBulletSpeedOld"] = currentWeapon.BulletMoveSpeed;
        values["WeaponBulletSpeedNew"] = upgradedWeapon.BulletMoveSpeed;
        values["WeaponCooldownOld"] = currentWeapon.CoolDownTime;
        values["WeaponCooldownNew"] = upgradedWeapon.CoolDownTime;
        values["WeaponDetectionSizeOld"] = currentWeapon.DetectionSize.x;
        values["WeaponDetectionSizeNew"] = upgradedWeapon.DetectionSize.x;
    }

    protected override bool TryCreateWeapon(
        UpgradeCardOption card,
        ref SystemState state,
        out ShotgunWeapon weapon)
    {
        weapon = default;
        var weaponId = card.WeaponId.ToString();
        if (!TryGetCardConfig<ShotgunWeaponCardConfig>(
                card,
                state.EntityManager,
                out var cardConfig) ||
            !state.EntityManager.HasComponent<WeaponCardConfig>(card.CardConfigEntity))
        {
            Debug.LogWarning($"武器卡 {weaponId} 缺少霰弹枪武器卡牌配置。");
            return false;
        }

        var weaponCommonConfig = state.EntityManager.GetComponentData<WeaponCardConfig>(card.CardConfigEntity);

        if (weaponCommonConfig.WeaponBulletPrefab == Entity.Null)
        {
            Debug.LogWarning($"武器卡 {weaponId} 缺少子弹预制体。");
            return false;
        }

        if (!state.EntityManager.Exists(weaponCommonConfig.WeaponBulletPrefab) ||
            !state.EntityManager.HasComponent<StraightBulletData>(weaponCommonConfig.WeaponBulletPrefab))
        {
            Debug.LogWarning($"武器卡 {weaponId} 的预制体缺少 StraightBulletData。");
            return false;
        }

        var enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer < 0)
        {
            Debug.LogWarning("项目中没有配置 Enemy Layer。");
            return false;
        }

        weapon = WeaponRuntimeUtility.Shotgun(new Unity.Collections.FixedString64Bytes(weaponId),
            weaponCommonConfig.WeaponBulletPrefab, math.max(ShotgunPattern.MinimumCooldown, cardConfig.BaseCooldown),
            math.max(float3.zero, new float3(cardConfig.BaseDetectionSize)),
            math.max(0f, cardConfig.BaseMoveSpeed), math.max(0, cardConfig.BaseAttackDamage));

        return true;
    }

    protected override void EnsureSupportComponents(Entity playerEntity, ref SystemState state)
    {
        WeaponRuntimeUtility.EnsureSupport(state.EntityManager, playerEntity, PlayerWeaponOptionType.Shotgun);
    }
}
