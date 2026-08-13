using UnityEngine;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.Physics;
using Unity.Burst;

//该脚本将用于给玩家或怪物加上ECS组件

#region 组件
public struct InitializeCharacterFlag : IComponentData,IEnableableComponent{} 
//角色移动方向组件
public struct CharacterMoveDirection : IComponentData
{
  //移动方向 一个XVlaue 一个YValue
  public float3 Value;
}
//角色移动速度组件
public struct CharacterMoveSpeed : IComponentData
{
  public float Value;
}
public struct CharacterRotationSharpness : IComponentData
{
  public float Value;
}
//最大生命值组件
public struct CharacterMaxHp : IComponentData
{
  public float Value;
}
//当前生命值组件
public struct CharacterCurrentHp : IComponentData
{
  public float Value;
}
//受伤害组件 伤害缓冲区 表示“一个实体可以拥有一组同类型的数据”，也就是 ECS 的动态缓冲区组件。
//某个实体可以在同一帧收到多次伤害，每一次伤害都往它的 DamageThisFrame 缓冲区追加一条记录。
public struct DamageThisFrame : IBufferElementData
{
  public float Value;
}
#endregion
#region Baker阶段
public class CharacterAuthoring : MonoBehaviour
{
  //定义移动速度
  public float moveSpeed = 5f;
  public float rotationSharpness = 8f;
  //最大生命值
  public float maxHp = 100f;
  private class Baker :Baker<CharacterAuthoring>
  {
    public override void Bake(CharacterAuthoring authoring)
    {
      //创建实体 
      // 获取当前 CharacterAuthoring 所在 GameObject 烘焙后对应的 ECS 主实体，并声明它的 Transform 会在运行时动态变化。
      var entity = GetEntity(TransformUsageFlags.Dynamic);
      //添加初始化组件
      AddComponent<InitializeCharacterFlag>(entity);
      //添加组件
      //添加移动方向组件 将有我们后续动态输入变化 所以我们只添加给他
      AddComponent<CharacterMoveDirection>(entity);
      //添加移动速度组件 设置一个初始移动速度值
      AddComponent<CharacterMoveSpeed>(entity, new CharacterMoveSpeed { Value = authoring.moveSpeed });
      AddComponent<CharacterRotationSharpness>(entity, new CharacterRotationSharpness { Value = authoring.rotationSharpness });
      //添加最大生命值组件
      AddComponent<CharacterMaxHp>(entity, new CharacterMaxHp { Value = authoring.maxHp });
      //添加当前生命值组件
      AddComponent<CharacterCurrentHp>(entity, new CharacterCurrentHp { Value = authoring.maxHp });

      //添加伤害缓冲区
      AddBuffer<DamageThisFrame>(entity);

      //添加销毁组件 并一开始设置为false 生命归0时将其启用并销毁
      AddComponent<DestroyEntityFlag>(entity);
      SetComponentEnabled<DestroyEntityFlag>(entity, false);
    }
  }

 
}
  #endregion
 #region System阶段
 //指定它在 ECS 的初始化阶段运行
 [UpdateInGroup(typeof(InitializationSystemGroup))]
 //初始化System
//  锁住角色的物理旋转 标记该角色已经初始化
 public partial struct CharacterInitializationSystem : ISystem
{
  // 每次 ECS 初始化阶段运行
  // -> 找到有 PhysicsMass 且仍需要初始化的角色
  // -> 禁止这些角色发生物理旋转 防止碰撞造成角色运动偏移
  // -> 关闭初始化标记
  // -> 以后跳过该角色
  [BurstCompile]
  public void OnUpdate(ref SystemState state)
  {
    foreach(var (mass,shouldInitialize) in SystemAPI.Query<RefRW<PhysicsMass>,EnabledRefRW<InitializeCharacterFlag>>())
    {
      mass.ValueRW.InverseInertia =float3.zero;
      // 关闭初始化标记。之后该实体不再匹配这个查询，所以不会每帧重复执行锁定操作。
      shouldInitialize.ValueRW = false;
    }
  }
}
  //需要加上partial关键字 MoveSystem
  public partial struct CharacterMoveSystem : ISystem
  { 
    [BurstCompile]
    //OnUpdate就像MonoBehaviour的Update生命周期
    public void OnUpdate(ref SystemState state)
    {
      var deltaTIme = SystemAPI.Time.DeltaTime;
      foreach(var (transform,velocity, moveDirection, moveSpeed, rotationSharpness) in SystemAPI.Query<RefRW<LocalTransform>,RefRW<PhysicsVelocity>, CharacterMoveDirection, CharacterMoveSpeed, CharacterRotationSharpness>())
      {
        //角色移动
        var moveStep3D = moveDirection.Value * moveSpeed.Value; 
        velocity.ValueRW.Linear = new float3(moveStep3D.x,0,moveStep3D.y);
        //角色旋转
        var moveDirection3D =new float3(moveDirection.Value.x, 0f, moveDirection.Value.y);

        if (math.lengthsq(moveDirection3D) > 0.0001f)
        {
          var targetRotation = quaternion.LookRotationSafe(math.normalizesafe(moveDirection3D), math.up());
          //插值实现旋转
          var interpolation = 1f - math.exp(-rotationSharpness.Value * deltaTIme);
          transform.ValueRW.Rotation = math.slerp(transform.ValueRO.Rotation, targetRotation, interpolation);
}
        
        
      }
    }
 
  }
  //处理本帧受到的所有伤害的组件
  public partial struct ProcessDamageThisFrameSystem : ISystem
  {
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
  {
       // SystemAPI.Query<...> 用于筛选符合条件的实体（Entity）。
        // RefRW<CharacterCurrentHp>: 获取“当前生命值”组件的读写引用 (Read-Write)。
        // DynamicBuffer<DamageThisFrame>: 获取“本帧受到的伤害列表”缓冲区。
        // .WithPresent<DestroyEntityFlag>(): 仅筛选那些身上已经挂载了 DestroyEntityFlag 组件的实体。
        // .WithEntityAccess(): 允许在循环中访问当前实体的 Entity ID，以便后续操作该实体。
    foreach(var (currentHp, damageThisFrame, entity) in SystemAPI.Query<RefRW<CharacterCurrentHp>, DynamicBuffer<DamageThisFrame>>()
    .WithPresent<DestroyEntityFlag>().WithEntityAccess())
    {
      if (damageThisFrame.IsEmpty)
      {
        continue;
      }
      foreach(var damage in damageThisFrame)
      {
        currentHp.ValueRW.Value -= damage.Value;
      }
      //本帧伤害处理完成后清除缓冲
      damageThisFrame.Clear();
      if(currentHp.ValueRW.Value <= 0)
      {
        //如果角色生命值小于等于0 则销毁角色
         // 启用实体上的 DestroyEntityFlag 组件。
          // 注意：这里并没有直接销毁实体，而是开启一个“标记”。 销毁是有DestoryEntityFlag.cs里的系统来处理的
        SystemAPI.SetComponentEnabled<DestroyEntityFlag>(entity, true);
      }

    }
  }
  }
  #endregion  
 
 