# ECS SurvivorsLike 开发状态

## ECS 脚本结构化分区

- [x] 为 ECS Authoring、Baker、System 和 Job 代码统一增加 `#region/#endregion` 分区。
- [x] 整理子弹、敌人、Boss、刷怪器、波次、玩家生成、掉落物、武器、角色死亡/消融和实体销毁相关脚本。
- [x] 补充商店系统和武器卡牌配置的对应代码区域。
- [x] 本次只调整代码组织，不改变运行逻辑。
- [ ] Unity 重新导入脚本后确认无编译错误。

## 波次切换生命恢复

- [x] 玩家实际进入下一波时，将 `CharacterCurrentHp` 恢复为当时最新的 `CharacterMaxHp`。
- [x] 恢复时点位于属性选卡完成、商店购买完成且玩家点击进入下一波之后，因此会采纳本波全部属性卡与道具卡带来的最大生命变化。
- [x] 该逻辑不重置复活次数、无敌状态、金币或其他局内属性。
- [ ] 在 Unity Play Mode 验证属性卡/道具修改最大生命后，点击进入下一波会按最终上限满血。

## 动态玩家生成

- [x] 将 SubScene 中的玩家本体改为禁用，不再把场景玩家作为运行时唯一实体来源。
- [x] 新增 `PlayerSpawnAuthoring`，使用 `EntityPrefabReference` 登记 `Player.prefab` 的 ECS 预制体。
- [x] 新增 `PlayerSpawnSystem`，等待预烘焙 ECS 预制体加载后，在运行时实例化唯一的本地玩家。
- [x] 新增 `LocalPlayerTag` 和 `RemotePlayerTag`，为后续本地/远程玩家分流预留身份标记。
- [ ] 在 Unity 中重新烘焙 `EntityScene`，验证玩家只生成一个、出生位置正确且 HUD/相机/输入/波次系统正常。
- [ ] 后续将远程玩家生成参数接入网络房间和玩家 ID；当前系统仍以单机唯一 `PlayerTag` 为既有玩法边界。

实现边界：YooAsset 的 `LoadAssetAsync<GameObject>` 只返回普通 GameObject，不能在运行时自动执行 ECS Baker。当前玩家使用 Entities 1.3 的 `EntityPrefabReference` 加载已烘焙 ECS 预制体，再由 `EntityManager` 实例化；这保证 PlayerAuthoring、CharacterAuthoring、武器和物理组件完整保留。YooAsset 继续负责 GameScene 和 UI 等普通资源，后续若要让玩家实体本身由 YooAsset 交付，需要额外建立 ECS EntityPrefab 内容管线。

## 商店首次打开卡牌显示

- [x] 修复商店面板首次加载时卡牌预制体尚未注入，View 先缓存空渲染签名的问题。
- [x] `UpgradeShopPanelView.Configure` 在 YooAsset 子预制体注入后强制重绘当前卡牌和栏位。
- [x] 商店系统仅在本波补牌成功后才请求显示商店面板，避免用户看到空商店。
- [ ] 在 Unity Play Mode 验证每一波首次打开商店即显示四张卡，且锁定牌、购买补牌和手动刷新不回归。

## 动态玩家重开清理

- [x] 修复动态创建的玩家不会随 GameScene SubScene 卸载自动销毁，导致下一局遗留旧玩家的问题。
- [x] `UIManager.RestartGameAsync` 在加载下一局前主动销毁本局 `LocalPlayerTag` 玩家及其 LinkedEntityGroup。
- [x] `CameraTargetSingleton` 在场景销毁时清空静态引用；`MoveCameraSystem` 跳过无效 CameraTarget 引用，避免场景切换中访问已销毁 Transform。
- [ ] 在 Unity Play Mode 连续进行至少两次“对局结束 → 重新开始”，验证没有相机空引用、玩家重复和单例查询错误。

## 商店购买稳定性

- [x] 修复首次购买武器添加 ECS 组件后继续使用旧商店 Buffer 句柄的问题。
- [x] Play Mode 验证首次获得武器、武器升级、道具购买和购买后补牌。

## 对局结束与重新开始

- [x] 最后一波结束且 `RepeatLastWave=false` 时标记本局胜利，不再打开属性升级面板或商店。
- [x] `PlayerAuthoring` 增加可配置最大复活次数，0 表示第一次死亡直接结束本局。
- [x] 复活次数耗尽后启用 `PlayerGameOver`，停止自动复活和后续波次推进。
- [x] `RestartPanel` 通过 YooAsset 懒加载，胜利或失败时显示。
- [x] `BtnRestart` 重新加载 `Scene/GameScene` 开始新的一局。
- [ ] 在 Unity Play Mode 验证最后一波胜利、复活次数为 0、复活次数耗尽和重新开始。

## GameScene 场景完整性

- [x] 修复旧 UIManager 清理后 `SceneRoots` 指向 Transform FileID 导致的悬空引用。
- [x] 在 Unity 中重新打开并保存 `GameScene`，确认无 Broken PPtr、dangling Component 或 dangling Transform。

## DeathPanel Bridge

- [x] 移除 MainScene 和旧 GameScene UIManager 上残留的场景级 `PlayerDeathPanelBridge`。
- [x] DeathPanel Bridge 统一由 UIManager 运行时创建并注入 YooAsset 加载器。
- [x] Unity Play Mode 验证死亡、复活以及重复死亡循环无重复 Bridge 和异常日志。

## YooAsset 可选资源包

- [x] 资源包初始化改为完全以 `PackageUpdateConfig.json` 为准。
- [x] 移除 `Code` 包必须存在且必须排在最后的限制。
- [x] 未配置 `Code` 时跳过 HybridCLR DLL/AOT 元数据加载。
- [x] 当前启动配置只保留实际使用的 `UIPrefab` 和 `Scene`。
- [ ] 后续真正接入代码热更新时，再将 `Code` 加入配置并验证 DLL 加载流程。

## YooAsset 启动配置

- [x] 修复 `PackageUpdateConfig.json` 尾逗号导致的 JSON 解析失败。
- [x] 恢复 `UIPrefab`、`Prefab`、`Scene`、`Code` 四个启动资源包配置，并确保 `Code` 位于最后。
- [ ] 重新构建/生成 `DefaultPackage` 后在 Unity Play Mode 验证启动流程。

## MainScene 与全局 UIManager

- [x] UIManager 移动到 MainScene，并使用 `DontDestroyOnLoad` 跨场景持久化。
- [x] UIManager 自动创建持久化 Overlay Canvas，统一管理低频 UI 面板。
- [x] `UpgradeAttrPanel`、`UpgradeShopPanel`、`DeathPanel`、`PausePanel` 接入 `UIPrefab` 包懒加载。
- [x] 主界面开始按钮通过 `YooAssetManager.LoadSceneAsync` 异步加载 `Scene/GameScene`。
- [x] 场景切换时自动隐藏低频 Overlay，避免面板状态残留。
- [x] GameScene 保留 GameHud 及其 Bridge 的场景级管理，UIManager 不持有失效的 GameHud 引用。
- [x] GameRuntime 资源程序集允许被游戏运行时代码引用，启动完成状态由 `AssetLauncher.IsReady` 提供。
- [x] 资源启动失败由 `AssetLauncher.IsFailed` 标记，避免 UI 无限等待；UIManager 清理跨场景重复 EventSystem。
- [x] 在 Unity Play Mode 验证资源包初始化、开始按钮加载 GameScene、面板首次加载和缓存复用。
- [x] 将商店卡牌、属性卡牌和武器/道具槽位预制体迁移到 YooAsset，移除 UIManager Inspector 的临时资源引用。

## 架构约束：武器成长数据分层

- [x] 确定 ScriptableObject/Inspector 只保存武器基础模板，不承担玩家存档。
- [x] 确定玩家 Entity 武器组件保存本局实际运行值，局内卡牌直接修改该组件。
- [x] 确定天赋树永久成长单独保存，并在新对局开始时叠加到武器初始值。
- [x] 确定武器卡不重复保存基础速度、基础伤害和子弹 Prefab，统一从 `WeaponAndBulletSO` 解析。
- [x] 确定武器基础冷却和基础索敌范围由 `WeaponAndBulletSO` 统一配置，卡牌只保存局内加成。
- [ ] 实现天赋树永久成长存档与对局初始化流程。
- [x] 实现武器卡首次添加武器组件，以及对已有武器组件的等级和数值升级。

## V0 - 简化 UIManager 面板控制

- [x] UIManager 移除 ECS 轮询逻辑。
- [x] 升级生成系统只在波次结束后打开升级面板。
- [x] 选择消费系统直接关闭升级面板。
- [x] 在 Unity Play Mode 验证多轮升级的打开和关闭。

## V0 - UIManager 控制升级面板

- [x] UIManager 监听升级选择状态。
- [x] 波次结束且存在待选升级时打开整个升级面板。
- [x] 选择完成后清理并关闭整个升级面板。
- [x] 在 Unity Play Mode 验证多轮升级面板重复打开和关闭。

## V0 - 升级时显示卡牌面板

- [x] 波次结束后等待升级选择时显示完整卡牌面板。
- [x] 选择结束后隐藏面板并清理卡牌实例。
- [x] 增加容器和预制体绑定检查。
- [x] 在 Unity Play Mode 验证升级显示、点击选择和下一轮卡牌刷新。

## V0 - 修复卡牌 UI ECS 世界检查

- [x] 移除不存在的 `EntityManager.IsCreated` API 调用。
- [x] 使用 `World.IsCreated` 管理卡牌面板查询生命周期。
- [x] 在 Unity 中重新编译并验证卡牌面板显示和点击。

## V0 - 升级卡牌 UI 动态创建基础

- [x] 增加单张卡牌显示和点击脚本。
- [x] 增加卡牌面板动态创建脚本。
- [x] 点击卡牌后向 ECS 提交 `SelectedIndex`。
- [x] 在 Unity Inspector 绑定容器和文本引用，并通过 YooAsset 加载卡牌预制体完成 Play Mode 验证。

## V0 - 多次升级逐轮三选一

- [x] 每次升级生成一组三选一卡牌。
- [x] 玩家选择后只消费一次待选择次数。
- [x] 多级升级按轮次依次生成卡牌，不会同时覆盖选项。
- [x] 接入 UI/输入写入 `SelectedIndex`。
- [x] 应用被选卡牌的属性效果。

## V0 - CardAuthoring 适配属性卡 SO

- [x] 将属性卡 SO 烘焙为 ECS 卡牌池数据。
- [x] 从卡牌池生成最多三张当前升级选项。
- [x] 保留卡牌 ID、属性类型和属性数值。
- [x] 移除重复的 `UpgradeCardType`，统一使用效果类型和属性类型描述卡牌。
- [x] 武器卡接入武器系统，并通过 `CardEffect` 应用首次获得和同名升级效果。

## V0 - ScriptableObject 卡牌定义

- [x] 新增可创建的 `UpgradeCardDefinition` ScriptableObject。
- [x] 支持属性加成卡和武器卡两类效果。
- [x] 支持在 `CardAuthoring` 中配置卡牌列表。
- [ ] 将卡牌资源转换为运行时选项并应用选择效果。

## V0 - 升级卡牌数据层

- [x] 定义升级卡牌类型。
- [x] 增加玩家当前升级选项动态缓冲区。
- [x] 增加等待升级选择状态。
- [x] 生成固定三选一选项数据。
- [x] 接入选择输入并应用属性卡与武器卡升级效果。

## V0 - 升级选择状态

- [x] 增加玩家待处理升级选择状态。
- [x] 将升级事件转换为待选择次数并清除原事件。
- [x] 接入卡牌生成和选择 UI，消费 `PendingSelections`。

## V0 - 稳定化升级待处理事件

- [x] 升级事件记录待处理升级次数。
- [x] 升级事件不再只持续一帧。
- [x] 卡牌系统消费升级事件后清零并禁用组件。

## V0 - 升级经验扣除修复

- [x] 升级时扣除当前等级所需经验。
- [x] 保留超过升级阈值的溢出经验。
- [ ] 在 Unity Play Mode 验证 5 经验升至 2 级后当前经验归零，之后累计 10 经验升至 3 级。

## V0 - 经验等级基础系统

- [x] 增加玩家等级和下一级经验阈值组件。
- [x] 增加升级事件组件，为后续卡牌选择提供入口。
- [x] 将经验累计与等级判断拆分为独立系统。
- [ ] 在 Unity Play Mode 验证经验达到阈值后升级。

## V0 - 经验球吸附与拾取

- [x] 增加玩家经验值组件。
- [x] 增加经验球吸附和拾取系统。
- [x] 经验球拾取后进入统一销毁标记流程。
- [ ] 在 Unity Play Mode 验证吸附、拾取、经验累计和死亡状态下不吸附。

## V0 - 经验球生成缩放修复

- [x] 生成经验球时保留 `ExpBall.prefab` 的 Rotation 和 Scale，仅使用敌人位置。
- [ ] 在 Unity Play Mode 中验证不同敌人缩放下经验球显示大小保持一致。

## V0 - 经验掉落第一步

- [x] 增加敌人经验球 Prefab 和经验值配置。
- [x] 增加敌人死亡生成经验球系统。
- [x] 修复经验字段错误放入 `EnemyAttackData` 的组件职责和非托管类型问题。
- [ ] 在 Unity Play Mode 验证敌人死亡后只生成一个 ExpBall。

## V0 - 消融销毁修复

- [x] 修复子渲染实体缺少 `DestroyEntityFlag` 导致的异常。
- [x] 非玩家角色在根实体消融完成后设置销毁标记。
- [x] 使用带 `DestroyEntityFlag` 的实体查询写入销毁状态，避免缺少组件异常。
- [x] 修复消融系统 `foreach` 被旧注释吞掉导致的 CS1022 编译错误。
- [x] 完整重写 `CharacterDissolveSystem`，恢复可维护且结构正确的消融流程。
- [x] 敌人身体和子物体使用消融材质。
- [x] 销毁系统按 `LinkedEntityGroup` 清理敌人根实体和子实体。
- [x] 同时通过 `LinkedEntityGroup` 和 `Child` 初始化玩家子渲染实体的消融组件。
- [x] 在 Unity Play Mode 验证敌人先消融后整体销毁。
- [x] 在 Unity Play Mode 验证怪物消融后销毁、玩家消融后复活。

## V0 - Dissolve verification

- [x] Declared Shader Graph _DissolveAmount as Hybrid Per Instance for Entities Graphics overrides.
- [x] Reimport the Shader Graph and verify death dissolve and respawn reset in Play Mode.

> 这是项目当前进度的事实来源。开始新的开发对话前，先读取本文件、`Project_Requirements_Interview.md` 和 `Project_Blueprint.md`。
>
> 每次完成一个功能、切换版本或改变技术决策，都要更新本文件；具体演进过程记录在 `Development_Log.md`。

## 当前版本

```text
当前阶段：V0 单机完整玩法
阶段状态：需求已确认，尚未完成实现
下一阶段：V1 Fantasy 双人房间联机
```

## 版本定义

- V0：单机完整 SurvivorsLike 循环
- V1：Fantasy 单进程双人房间联机
- V2：账号持久化、预测校正、断线重连和同步增强
- V3：完整作品版，包含更多内容、匹配、部署、测试和高级回滚

## 已确认的核心决策

- 游戏类型：俯视角 3D SurvivorsLike PvE 合作
- 第一版联机人数：最多 2 人
- 第一版房间：大厅、创建房间、加入房间、准备、开始
- 第一版服务端：本机单个 Fantasy Server
- 第一版同步：服务端权威、客户端预测本地移动、远端快照插值
- 第一版 Tick：服务端 30 Hz，快照 20-30 Hz
- 第一版回滚：本地玩家状态校正和输入重放；完整回滚后续实现
- 第一版地图：一张固定地图
- 第一版武器：直线子弹、环绕伤害、范围伤害
- 第一版敌人：普通近战、远程敌人、小 Boss
- 优先推迟：自动匹配、断线重连、完整回放

## V0 待完成模块

- [x] 完成第一轮玩家移动、子弹移动和伤害系统阶段整理
- [x] 接入玩家/敌人共用死亡标记和统一死亡处理系统；死亡 UI 和复活次数规则待补充
- [ ] 完成三种武器
- [x] 完成普通近战敌人、远程敌人和第一种 Boss 的代码实现；Play Mode 验证待完成
- [ ] 完成敌人生成和波次
- [ ] 完成伤害管线：攻击来源 -> 命中 -> 修正 -> 护甲 -> 生命 -> 死亡
- [x] 完成经验、等级和卡牌选择
- [x] 完成掉落和拾取
- [ ] 完成 5-10 分钟对局循环
- [ ] 完成性能基准和网络前置数据结构

## V1 待完成模块

- [ ] 创建 Fantasy Server 工程
- [ ] Unity 接入 Fantasy.Unity
- [ ] 定义并导出 Outer 协议
- [ ] 创建和加入房间
- [ ] 房间准备和开始
- [ ] 双人玩家输入同步
- [ ] 服务端玩家实体
- [ ] 服务端快照
- [ ] 本地玩家预测
- [ ] 远端玩家插值
- [ ] 服务端敌人和战斗权威
- [ ] 联机调试面板

## V2 待完成模块

### 账号与持久化

- [ ] MongoDB 账号注册/游客账号
- [ ] 登录、登出和账号状态
- [ ] 角色数据持久化
- [ ] 角色解锁内容持久化
- [ ] 局外成长数据持久化
- [ ] 存档版本和迁移策略
- [ ] 数据库异常处理和启动检查

### 房间与连接增强

- [ ] 房间密码
- [ ] 踢出玩家
- [ ] 房主转移
- [ ] 断线重连窗口
- [ ] 重连后的房间和战斗状态恢复
- [ ] 连接超时和异常清理

### 同步与预测增强

- [ ] 输入 Tick 序号
- [ ] 服务端最后确认输入 Tick
- [ ] 客户端输入历史
- [ ] 本地玩家状态校正
- [ ] 未确认输入重放
- [ ] 预测误差阈值和修正策略
- [ ] 子弹预测
- [ ] 技能预测
- [ ] 命中校正
- [ ] 局部服务端回滚评估

### 测试与性能

- [ ] 网络延迟模拟
- [ ] 丢包和抖动模拟
- [ ] 同步一致性测试
- [ ] 预测收敛测试
- [ ] 断线重连测试
- [ ] 快照差分或量化优化
- [ ] 带宽统计和快照大小优化
- [ ] 对象池和实体池优化

## V3 待完成模块

### 多人功能

- [ ] 最大四人合作房间
- [ ] 自动匹配
- [ ] 取消匹配和匹配超时
- [ ] 匹配失败回退到房间模式
- [ ] 完整断线托管策略
- [ ] 房主离开和房间结算保护

### 内容扩展

- [ ] 更多可选角色
- [ ] 更多武器和武器进化
- [ ] 更多技能和升级卡牌
- [ ] 更多普通敌人
- [ ] 多阶段 Boss
- [ ] 随机地图或地图模块组合
- [ ] 完整 A* 或导航网格寻路
- [ ] 地图障碍物和出生点规则
- [ ] 更完整局外成长

### 高级同步

- [ ] 固定 Tick 纯 C# 模拟层
- [ ] 子弹和命中回滚
- [ ] 服务端历史状态保存
- [ ] 延迟补偿
- [ ] 状态误差校验
- [ ] 网络输入记录
- [ ] 可选对局回放

### 工程与部署

- [ ] 自动化协议测试
- [ ] Handler 测试
- [ ] 战斗数值测试
- [ ] 压力测试
- [ ] 多进程 Gate/Map/Battle 评估
- [ ] Docker/Linux 部署
- [ ] 服务端配置管理
- [ ] 日志、监控和异常恢复

### 展示与作品打磨

- [ ] 完整网络调试面板
- [ ] 性能报告
- [ ] 带宽和延迟报告
- [ ] 同屏实体数量报告
- [ ] 架构图和模块说明
- [ ] 一键运行说明
- [ ] 联机演示场景
- [ ] 面试技术总结

## 当前已知问题

- 已将 `Assets/Prefabs/Enemy/Enemy.prefab` 的 `AttackDamageValue` 修正为 10，后续需要在实际运行中校准数值。
- 当前项目还没有 Fantasy 客户端或 Fantasy 服务端工程。
- 当前没有波次结算和完整复活规则；经验、卡牌、掉落和基础复活原型已经接入。
- 当前玩法系统主要依赖 Unity ECS 运行时，尚未抽象固定 Tick 网络模拟层。

## 开发规则

1. 先完成当前版本的验收条件，再进入下一个版本。
2. 不为了提前做联机而破坏 V0 的可运行单机循环。
3. 网络协议修改必须更新源 `.proto`，不能手改生成文件。
4. 重要决策、延期功能和阶段切换必须记录在本文件。
5. 每次修改后说明改动文件、验证方式和剩余风险。
6. 如果上下文不足，先读取本文件恢复项目状态，再继续编码。

## 网络开发学习协作规则

项目作者是网络游戏开发初学者，后续进行 Fantasy 和联机功能开发时，必须采用教学型协作，而不是只交付代码。

每次网络开发任务必须遵循以下顺序：

1. 先用项目中的实际例子解释相关概念，例如客户端、服务器、Session、房间、消息、快照、权威状态和预测。
2. 明确本次功能解决什么问题，以及它在整局联机流程中的位置。
3. 画清或文字说明客户端 -> 服务器 -> 客户端的数据流和生命周期。
4. 说明为什么选择当前 Fantasy API、消息接口和 ECS Bridge 边界，并说明暂不采用的替代方案。
5. 再修改最小范围代码，并解释每个新文件、类型、字段、方法的职责。
6. 运行编译或最小验证，说明如何观察日志、如何复现成功结果和如何定位常见失败。
7. 最后复盘本次学到的概念、当前限制和下一步。

任何没有解释来源、职责、时序和验证方法的网络代码，都视为未完成。协议必须先写 `.proto` 再导出；生成文件不得手工修改；网络传输对象不得直接进入 Burst ECS 高频 Job。后续每次网络任务都要把必要的学习说明同步写入开发日志。

## 更新记录

| 日期 | 版本 | 变更 | 状态 |
|---|---|---|---|
| 2026-08-10 | V0 | 完成需求访谈、项目蓝图和当前 ECS 审计 | 进行中 |
| 2026-08-10 | V0 | 统一 ECS 世界时间、整理移动/物理/伤害阶段、修正敌人攻击伤害 | 已修改，待 Unity 运行验证 |
| 2026-08-10 | V0 | 增加 CharacterDead、玩家死亡停止行为和 3 秒自动复活原型 | 已修改，待 Unity 运行验证 |
| 2026-08-10 | V0 | 增加 CharacterDeathHandled 和 CharacterDeathResolutionSystem，统一处理玩家保留/敌人销毁 | 已修改，待 Unity 运行验证 |
| 2026-08-21 | V1 准备 | 确立网络开发教学型协作规则：以零基础为前提，按概念、数据流、代码、验证和复盘逐步学习 | 已确认，后续 V1/V2 遵循 |
## 最近修复

- [x] 修复死亡系统对禁用 Enableable Component 的错误查询过滤。
- [x] 修复敌人死亡后启用 `DestroyEntityFlag` 并交给统一销毁系统。
- [x] 修复玩家死亡后 3 秒复活，并允许下一次死亡重新处理。
- [x] 在 Unity Play Mode 完成死亡、销毁、复活回归测试。
## 最近修复

- [x] 死亡玩家不再作为敌人移动索敌目标。
- [ ] 死亡角色退出 Unity Physics 碰撞。
- [x] 玩家死亡 Shader 消融效果。
## 最近修复

- [x] 玩家死亡后敌人保留死亡前的移动方向。
- [ ] 在 Unity Play Mode 验证玩家复活后敌人重新追踪。
## 最近修复

- [x] 死亡角色暂存并移除 `PhysicsCollider`。
- [x] 玩家复活无敌结束后恢复原始 `PhysicsCollider`。
- [ ] 在 Unity Play Mode 验证死亡和复活的物理碰撞状态。
## 代码规范

- [x] 建立 `Doc/Code_Standards.md`，统一注释、解耦、可读性和 ECS 修改规范。
## V2 新增待执行内容

- [ ] 美术资源替换后适配自定义角色 Shader 的死亡消融效果。
- [ ] 有源码时在原 Shader 中加入消融逻辑。
- [ ] 无源码时制作独立的消融 Shader 变体。
- [ ] 将消融参数接入 ECS/Entities Graphics。
## V0 最近进展

- [x] 第一批 ECS 性能优化：直线子弹、远程敌人、敌方子弹和环绕物更新改为 Burst `IJobEntity + ScheduleParallel`。
- [ ] 在 Unity Burst Inspector 和 Development Build Profiler 中验证第一批 Job 的实际编译与性能收益。
- [x] 为关闭 Domain/Scene Reload 的编辑器配置增加 YooAsset 静态状态重置和场景加载互斥，降低 PlayMode 切场景卡死风险。
- [ ] 在 Unity 中连续进入 PlayMode、重复点击开始和重开，验证场景加载互斥与资源系统重置。

- [x] 为 `EnemyWaveSystem` 增加波次刷怪数量调试日志，支持 B 组敌人压力测试观察普通敌人、Boss 和总生成数。

- [x] 创建并验证基础角色消融 Shader Graph。
- [x] 将 `CharacterDissolve1` 材质应用到玩家身体和眼睛。
- [x] 新增 ECS `CharacterDissolveAmount` 材质属性和消融系统。
- [ ] 在 Unity Play Mode 验证死亡消融和复活恢复。
## V0 最近进展

- [x] 为角色子渲染实体添加消融属性和根实体归属关系。
- [x] 同步角色根实体与所有子渲染实体的消融进度。
- [ ] 在 Unity Play Mode 验证身体、眼睛和复活后的材质恢复。
## V0 最近修复

- [x] 修复物理事件 Job 直接访问不存在 `DamageThisFrame` 缓冲区的问题。
- [ ] 在 Unity Play Mode 复测敌人攻击和子弹命中。
## V0 最近修复

- [x] 修复 Baker 跨实体添加组件导致的 Player/Enemy 烘焙异常。
- [ ] 重新烘焙 SubScene 并验证子渲染实体消融初始化。
## V0 最近修复

- [x] 修复 Player Prefab 未保存消融材质引用的问题。
- [x] 重新烘焙 SubScene 并验证玩家身体和 EyeCube 的消融效果。

## V0 最近进展

- [x] 完成移速、拾取范围、拾取速度和最大生命属性卡的运行时效果应用。
- [x] 当前一轮三选一卡牌使用无放回抽样，已抽出的卡不会在同一轮再次出现。
- [x] 玩家复活后获得临时无敌时间，无敌期间不扣血且仅屏蔽 Enemy 碰撞，保留地面和环境碰撞。
- [ ] 在 Unity Play Mode 验证选择卡牌后玩家属性实际变化，并验证多级升级逐轮应用效果。

## V0 最近进展

- [x] 将武器卡接入升级卡牌三选一流程，当前支持 `StraightBullet`。
- [x] 首次获得武器卡时向玩家 Entity 添加武器组件和冷却组件。
- [x] 同名武器卡只修改玩家 Entity 上的运行时速度和伤害，不修改 ScriptableObject。
- [x] 武器卡 Baker 根据 `WeaponId` 从 `WeaponAndBulletSO` 烘焙基础运行数据。
- [x] 支持武器卡升级冷却时间和索敌范围，分别使用减少值与增加值。
- [x] `Player.prefab` 绑定 `WeaponAndBulletSO`，并为 Baker 缺失配置增加明确错误提示。
- [ ] 在 Unity Play Mode 验证首次获得、同名升级和升级后子弹参数生效。
- [x] 将直线子弹的速度和伤害改为由 `StraightBulletWeapon` 在生成时写入 `BulletData`。
- [ ] 在 Unity Play Mode 验证默认子弹速度和伤害与迁移前一致。
- [x] 将默认直线子弹武器的数据、冷却组件和攻击系统拆分到 `Assets/Scripts/Weapon/StraightBulletWeapon.cs`。
- [ ] 在 Unity 重新导入脚本后验证默认武器仍能正常索敌、发射和命中。
- [x] 复活无敌期间清空玩家伤害，并在无敌结束后恢复原始玩家 Collider。
- [x] 复活无敌期间仅屏蔽 Enemy 碰撞和接触攻击，保留 Ground 与 Environment 碰撞。
- [x] 无敌期间再次死亡时仍移除临时 Collider，并保留原始 Collider 供下次复活恢复。
- [x] 修复复活后无敌倒计时未执行，导致 Enemy 碰撞过滤器无法恢复的问题。
- [ ] 在 Unity Play Mode 验证复活无敌期间的伤害免疫、怪物穿过、地面支撑和无敌结束后的碰撞恢复。

## V0 最近进展

- [x] 为每个波次增加可独立配置的持续时间，`0` 表示不限制时间。
- [x] 波次持续时间到达后清除场上仍存活的敌人，并直接销毁其根实体和子实体。
- [x] 超时清除不启用 `CharacterDead`，因此不会生成经验球；玩家正常击杀仍保留原有经验掉落流程。
- [x] 只有本波计划的敌人全部生成后，且场上敌人都被玩家击杀、倒计时尚未结束时，才允许提前结束本波；仍有敌人未生成时不会提前切波。
- [x] 升级产生的待选卡牌在波次进行中只累计次数，波次结束后才生成并展示卡牌面板。
- [x] 波次结束等待期间暂停 `WaveClearDelay`，直到玩家完成本波全部待选卡牌。
- [x] 新增远程敌人 `YuanChengEnemy`，支持独立配置攻击范围 `a`、停止距离 `b`、伤害、冷却和子弹速度。
- [x] 远程敌人进入攻击范围后发射 `YuanChengEnemyBullet`，子弹复用统一伤害缓冲、玩家无敌和销毁流程。
- [x] 远程敌人在停止距离附近保持与玩家的最小距离，近战敌人的通用追踪逻辑不会覆盖远程移动。
- [x] 修复远程子弹因禁用状态 `DestroyEntityFlag` 被 ECS 移动查询过滤，导致生成后停在原地的问题。
- [x] 修复远程子弹移动系统读取 `DestroyEntityFlag` 时与物理攻击 Job 的 SafetyHandle 并发冲突。
- [ ] 在 Unity Play Mode 验证远程敌人的追踪停距、攻击范围、子弹命中、子弹超时销毁和玩家无敌期间的行为。
- [ ] 在 Unity Play Mode 验证波次超时清场、无经验掉落、提前清场和下一波等待时间。

## V0 最近进展

- [x] 新增第一种 Boss `BossOneEnemy` 的独立 `BossOneAuthoring`，不再复用或叠加 `YuanChengEnemyAuthoring`。
- [x] Boss 复用 `CharacterAuthoring`、`ExperienceAndGoldAuthoring`、通用 `EnemyMoveToPlayerJob` 和 `EnemyAttackSystem`，具备高生命、近战追踪和接触攻击。
- [x] 新增 `BossOneBarrageSystem`，按独立冷却向玩家方向发射环形 `YuanChengEnemyBullet` 弹幕。
- [x] Boss 预制体默认配置为生命 1000、移动速度 1.5、接触伤害 40、接触冷却 1 秒、8 发弹幕、弹幕伤害 15、弹幕冷却 3 秒。
- [ ] 在 Unity 中重新烘焙 Boss 预制体所属 SubScene，验证近战接触伤害、环形弹幕、子弹命中、死亡消融和经验掉落。
- [ ] 在 `EnemyWaveConfig` 中选择一个独立波次引用 `BossOneEnemy`，再验证 Boss 波次结束、超时清场和卡牌流程。

## V0 最近进展

- [x] 确定 UI 采用轻量 MVVM：ECS 作为权威 Model，UI Bridge 转换状态，ViewModel 保存 UI 状态，View 只负责显示。
- [x] 在 `Assets/Scripts/UI/ViewModel` 新增可观察 ViewModel 基类、升级卡牌 ViewModel 和升级选卡 ViewModel。
- [x] 在 `Assets/Scripts/UI/View` 新增 View 绑定基类，View 不直接依赖 `EntityManager`。
- [x] 新增 `UiLazyViewLoader`，支持 UI 预制体首次使用时实例化、隐藏时缓存、需要时释放。
- [x] `UIManager` 增加运行时 UI 根节点和懒加载入口，同时保留现有升级卡牌面板入口，确保本轮基础架构不会破坏现有流程。
- [x] 为 MVVM 基础代码、懒加载器和 UIManager 新增中文职责、生命周期和数据流注释。
- [x] 接入 `GameHudView/PlayerStatus`：同步玩家生命、经验、等级和金币；暂不处理头像。
- [x] `PlayerStatusBridge` 对玩家实体缺失或单例数量异常进行容错，等待有效玩家实体后再刷新 HUD。
- [x] 修正 `GameScene` 根 Canvas 的零缩放问题，确保 PlayerStatus 有机会正常渲染。
- [x] 修复 PlayerStatus/WaveStatus Bridge 在 Entities World 先销毁时重复释放 EntityQuery 的停止 Play Mode 异常。
- [x] 接入 `NotifyView` 波次开始提示：普通波次显示波次开始，Boss 波次追加高危 Boss 提示，2 秒后自动隐藏。
- [x] 在 Unity Play Mode 验证 NotifyView 初始波次、切波、Boss 波次和自动隐藏。
- [x] 为 `BossOneAuthoring` 增加可配置 Boss 名称，并烘焙到 `BossOneData.BossName`。
- [x] 在 Unity 中重新烘焙 Boss 预制体并验证实体中的 Boss 名称。
- [x] 接入 `GameHudView/WaveStatusView`：同步当前波次、波次倒计时和剩余敌人数量。
- [x] WaveStatus 剩余敌人按“未生成数量 + 场上存活数量”计算，避免只剩未生成敌人时错误显示为 0。
- [x] WaveStatus 区分单波 `IsWaveEnded` 和整场 `IsFinished`，避免清波等待期间继续显示“波次进行中”。
- [x] 在 Unity Play Mode 验证 WaveStatus 的波次切换、击杀、超时清场和最终结束状态。
- [x] 敌人波次支持单波多种普通敌人预制体和整数权重随机生成。
- [x] 在 Unity Inspector 配置多敌人权重并通过 Play Mode 验证生成分布。
- [x] 删除波次旧单一敌人预制体字段。
- [x] 为波次增加可选 `BossPrefab` 和 `BossCount`，并将 Boss 未生成数量纳入波次结束和 HUD 剩余敌人计算。
- [x] 在 Unity Play Mode 验证 Boss 生成数量、生成顺序和波次结束条件。
- [x] 将当前升级选卡面板迁移为 MVVM View，并新增 ECS-to-UI Bridge。
- [x] 验证面板首次加载、缓存复用、隐藏和资源懒加载行为。

## V0 最近进展

- [x] 卡牌类型扩展为属性、武器、道具三类。
- [x] 为道具卡增加独立的 `ItemDescription` 描述字段，并贯通 ScriptableObject、ECS 卡牌池、当前选项和卡牌 UI。
- [x] 设计并实现道具卡的具体运行时效果，支持单属性兼容和多属性修改。

- [x] 在玩家 `PlayerAuthoring` 中新增 `PlayerGold` 实体组件和初始金币配置。
- [x] 在 `PlayerAuthoring` 中支持配置玩家初始金币，并在烘焙时限制为不小于 0。
- [x] 金币拾取系统已整合进 `ExperienceAndGoldPickupAuthoring.cs`，支持金币进入吸附范围后移动到玩家并写入 `PlayerGold`。
- [x] 制作金币预制体并接入敌人金币掉落。
- [x] 移除 `GoldPickupAuthoring`，金币预制体现在只负责外观；敌人死亡时动态添加金币数值和统一销毁标记。
- [x] 在 Unity 中重新烘焙场景并验证金币掉落、拾取后的实体销毁。
- [x] 实现金币 UI 和商店消费逻辑。

## Boss 状态 UI

- [x] 接入 `BossStatusView`：存活 Boss 显示可配置名称和当前血量。
- [x] Boss 的 `CharacterDead` 启用或场上不存在存活 Boss 时隐藏状态栏。
- [x] `BossStatusView` 保留 Bridge 所在根节点激活，只切换名称和血条内容的可见性。
- [x] 在 Unity Play Mode 验证 Boss 出现、受伤、死亡隐藏和下一只 Boss 重新显示。

## OverlayLayer 属性升级

- [x] 将升级生成入口切换为波次结束时的 `UpgradeAttrPanel`。
- [x] 本波没有升级时不打开属性升级面板。
- [x] 属性牌堆与武器道具牌堆建立 `PoolType` 分类，当前面板只抽属性牌。
- [x] 属性卡每轮最多四选一，并在选择后按剩余升级次数继续生成下一轮。
- [x] 刷新按钮从玩家金币扣费，费用按 1、2、4、8……翻倍，金币不足时不可刷新。
- [x] `UpgradeAttrCardView` 使用 `CardName` 和 `CardEffectText` 显示卡名与描述。
- [x] 修复 Bridge/View 初始化顺序导致刷新按钮费用文本固定为第一次费用的问题；只有包含 `{cost}` 的文本才会被识别为模板。
- [x] 在 Unity Play Mode 验证无升级不弹窗、四选一、跳过刷新、多级升级和波次恢复。

## OverlayLayer 商店

- [x] 卡牌 SO 增加 `Icon` 和 `Price` 字段，并贯通 ECS 卡池、属性面板和商店面板。
- [x] 商店牌堆只抽取 `UpgradeCardPoolType.Shop` 的武器/道具卡。
- [x] 商店支持购买、金币校验、价格显示、刷新费用翻倍和未锁定牌刷新。
- [x] 锁定牌在刷新和进入下一波后的商店中保留。
- [x] 武器首次获得/升级描述分别写入 `CardEffectText`；通用卡牌描述写入 `CardDescriptionText`。
- [x] 购买后展示武器最多 6 格、道具最多 10 格，并同步 Icon。
- [x] 商店和属性升级面板中的 `PlayerAttrView` 实时同步玩家当前属性。
- [x] 波次结束流程改为属性升级完成后打开商店，点击 `ButtonGoNext` 后才进入下一波。
- [x] Unity Play Mode 验证商店实际卡牌生成、刷新锁定、购买扣金、武器/道具效果和下一波切换。

## 道具卡多属性效果

- [x] `UpgradeCardDefinition` 支持配置多条 `ItemEffects` 属性修改。
- [x] 道具效果在卡牌专属 `CardConfigEntity` 上以 ECS Buffer 保存。
- [x] 道具购买时逐条应用多属性效果，支持正负数属性值。
- [x] 旧版只配置 `AttributeType/AttributeValue` 的道具自动兼容回退。
- [x] 在 Unity Inspector 配置一个同时增减多个属性的道具，并在 Play Mode 验证玩家属性和两个 `PlayerAttrView` 实时刷新。

## OverlayLayer 商店问题修复

- [x] 修复商店卡牌预制体引用类型不一致导致的 `InvalidCastException`。
- [x] 修复面板激活前 Bridge 配置未传递到 View 的初始化顺序问题。
- [x] 卡牌和槽位使用明确的 GameObject 预制体引用进行实例化。
- [x] 使用非泛型 `UnityEngine.Object.Instantiate` 绕过 Unity 旧序列化引用的泛型转换异常。
- [x] 改为实例化 UI 预制体根 `Transform`，通过实例 Transform 获取 GameObject。
- [x] 卡牌和槽位预制体统一迁移到 YooAsset `UIPrefab` 包，UIManager 只按地址加载并缓存，不再持有 Inspector 预制体引用。
- [x] 在 Unity Play Mode 验证商店四张卡牌、金币、锁定按钮和玩家栏位正常显示。
- [x] 修复首次购买武器时添加 ECS 组件导致 `ShopCardOption` DynamicBuffer 句柄失效的问题。
- [x] 在 Unity Play Mode 验证购买武器、武器升级和购买道具后商店补牌及栏位更新。

## 玩家死亡面板

- [x] 新增 `PlayerDeathPanelBridge`，同步玩家 `CharacterDead` 状态。
- [x] 玩家死亡时显示 `DeathPanel`。
- [x] 玩家复活时隐藏 `DeathPanel`。
- [x] 在 Unity Play Mode 验证死亡、等待复活、复活隐藏和重复循环。
- [x] 修复道具卡 `CardDescriptionText` 错误显示 `ItemDescription` 的字段映射问题。
