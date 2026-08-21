using Unity.Entities;
using UnityEngine;

#region 组件
// 领域实体只需要一个标记组件，运行时由领域武器系统负责同步位置和范围。
public struct AreaBulletData : IComponentData
{
}
#endregion

#region Baker阶段
public class AreaBulletAuthoring : BulletAuthoringBase
{
    private class Baker : Baker<AreaBulletAuthoring>
    {
        public override void Bake(AreaBulletAuthoring authoring)
        {
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            AddComponent<AreaBulletData>(entity);
        }
    }
}
#endregion
