using Unity.Entities;

#region 组件
// 每个环绕物实例保存的运行时数据。
public struct CircleBulletData : IComponentData
{
    public int AttackDamage;
}

// 每个环绕物分别记录它对每个敌人的伤害冷却时间。
public struct CircleBulletTargetCooldown : IBufferElementData
{
    public Entity Target;
    public float RemainingTime;
}
#endregion

#region Baker阶段
public class CircleBulletAuthoring : BulletAuthoringBase
{
    private class Baker : Baker<CircleBulletAuthoring>
    {
        public override void Bake(CircleBulletAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent(entity, new CircleBulletData());
            AddComponent(entity, new CircleBulletOrbit
            {
                Owner = Entity.Null,
                SlotIndex = 0,
                Angle = 0f,
            });
            AddBuffer<CircleBulletTargetCooldown>(entity);
        }
    }
}
#endregion
