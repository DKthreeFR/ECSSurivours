# ECS SurvivorsLike 开发日志

## 2026-08-20 - V0 - ECS 脚本结构化分区

改动：
- 按 `组件`、`Baker阶段`、`System阶段`、`Job阶段` 统一整理 ECS Authoring 和运行时脚本。
- 补齐直线子弹、远程敌人、远程敌人子弹、环绕武器、领域/直线武器、Boss、刷怪器、波次、动态玩家生成、掉落物、角色死亡/消融和实体销毁等脚本的区域划分。
- 为商店系统和武器卡牌配置补充对应的 `System`、`组件` 区域。
- 仅调整源码组织和注释分块，不修改组件字段、系统执行顺序、实体生命周期或 Job 调度逻辑。

验证：
- 已检查新增区域的 `#region` 与 `#endregion` 数量配对。
- 需要 Unity 重新导入脚本后确认编辑器无编译错误。

## 2026-08-20 - V0 - 第一批 ECS Burst/Jobs 性能优化

目标：
- 为高频、纯数值计算的 ECS 逻辑启用 Burst，并使用并行 Job 降低主线程遍历开销。

改动：
- `MoveBulletSystem` 改为 `MoveBulletJob : IJobEntity`，使用 `ScheduleParallel` 更新直线子弹位置。
- `YuanChengEnemyMoveSystem` 改为 `RangedEnemyMoveJob : IJobEntity`，并行计算远程敌人的接近、后退和停止方向。
- `YuanChengEnemyBulletMoveSystem` 改为 `YuanChengEnemyBulletMoveJob : IJobEntity`，并行更新敌方子弹位置和生命周期。
- `CircleBulletOrbitSystem` 改为 `CircleBulletOrbitJob : IJobEntity`，并行更新环绕物位置、旋转和攻击力。
- 为上述系统以及已有的角色移动、伤害处理、敌人移动和物理攻击 Job 补充 `[BurstCompile]` 入口。

边界：
- 波次状态机、商店/卡牌、玩家输入、复活碰撞体、YooAsset/UI 和包含结构变化的生成/销毁逻辑暂不强行并行化。
- 这些逻辑包含 `EntityManager` 结构变化、物理世界查询、托管对象或 UI 调用，直接改成并行 Job 会增加安全风险，且不一定带来收益。

验证：
- `dotnet restore ECSSurivours.sln --ignore-failed-sources` 成功。
- `dotnet build ECSSurivours.sln --no-restore` 通过，0 个错误；保留项目原有 1 个 UniTask 分析器警告。
- 仍需在 Unity 中确认 Burst Inspector 是否成功生成函数指针，并用 Profiler 对比优化前后的帧时间。
- 移除领域武器命中和玩家无敌倒计时中的高频 `Debug.Log`，避免 Console 输出干扰压力测试。

## 2026-08-20 - V0 - 防止 PlayMode 重复初始化和重复场景加载

问题：
- 编辑器启用了 `Enter Play Mode Options` 且同时关闭了 Domain Reload、Scene Reload；重复进入 PlayMode 时可能保留旧的静态资源包状态。
- 开始按钮、重开按钮或重复点击可能同时请求 YooAsset 的 `LoadSceneMode.Single` 场景切换。

改动：
- 增加 `RuntimeInitializeOnLoadMethod(SubsystemRegistration)`，每次进入 PlayMode 前重置 `AssetLauncher` 和 `YooAssetManager` 的静态状态。
- 若旧的 YooAsset 驱动仍存在，先调用 `YooAssets.Destroy()`，再重新初始化资源系统。
- 为场景加载增加互斥标记，场景加载期间忽略重复请求，并通过 `finally` 确保标记复位。
- 为 `AssetLauncher` 增加启动互斥，避免残留或重复启动器并行初始化 YooAsset。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 通过。
- 需要在 Unity 中连续进入 PlayMode 并点击开始，观察是否仍然出现卡死或重复初始化。

## 2026-08-20 - V0 - 修复环绕武器 Job 的组件别名冲突

问题：
- `CircleBulletOrbitJob` 同时通过查询写入环绕物 `LocalTransform`，又通过 `ComponentLookup<LocalTransform>` 读取玩家位置。
- Entities 安全系统无法证明两者不会指向同一容器，因此拒绝执行 Job 并报告 aliasing。

修复：
- 拥有者位置读取改为 `ComponentLookup<LocalToWorld>`，环绕物仍然只写自身 `LocalTransform`。
- 保持玩家世界坐标跟随行为，同时避免读写相同组件类型导致的容器别名。

验证：
- 待在 Unity Play Mode 验证环绕子弹正常跟随玩家且不再出现 `ComponentTypeHandle` aliasing 报错。

## 2026-08-20 - V0 - 修复商店首次购买武器的 DynamicBuffer 失效

问题：
- 商店首次购买武器时出现 `ObjectDisposedException: BufferTypeHandle<ShopCardOption> has been invalidated by a structural change`。

原因与修复：
- 首次获得武器会通过 `EntityManager.AddComponentData` 给玩家实体添加武器组件，属于 ECS 结构变化。
- 结构变化会使购买前取得的 `DynamicBuffer<ShopCardOption>` 句柄失效，但旧代码在 `CardEffect.ApplyEffect` 后仍使用该句柄移除已购买卡牌。
- 已在效果应用和已购买卡牌记录完成后重新获取 `ShopCardOption` Buffer，再删除卡牌并补充商店选项。

验证：
- 已通过 C# 编译验证。
- 需要在 Unity Play Mode 分别测试首次购买武器、购买已有武器升级和购买道具。

## 2026-08-20 - V0 - 修复 GameScene 悬空 FileID

问题：
- YooAsset 加载 `GameScene` 后，Unity 报告 `Broken text PPtr`、悬空 `MonoBehaviour` 和悬空 `Transform`。

原因与修复：
- 清理旧 UIManager 组件时，`GameScene.unity` 的 `SceneRoots` 错误保留了旧 UIManager 的 Transform FileID `12805183`，而场景根节点必须引用 GameObject FileID `12805181`。
- Unity 因此无法将该根节点及其组件正确关联，打开场景时产生悬空引用。
- 已将 `SceneRoots` 中的引用恢复为 `12805181`，保留旧 UIManager 为禁用对象，不参与运行时单例逻辑。
- 进一步发现旧 UIManager 的 YAML 对象声明行前多了一个空格（` --- !u!1 &12805181`），导致 Unity 根本没有注册该 GameObject；已修正为从行首开始的合法 YAML 文档对象声明。

验证：
- 已检查 `12805182` MonoBehaviour 和 `12805183` Transform 都重新指向 `12805181` GameObject。
- 需要在 Unity 中重新导入/打开 `GameScene`，确认不再出现 Broken PPtr；确认无误后保存场景。

## 2026-08-20 - V0 - 修复 PlayerDeathPanelBridge 未配置引用报错

问题：
- 运行时反复出现 `UnassignedReferenceException: The variable deathPanel of PlayerDeathPanelBridge has not been assigned`。

原因与修复：
- `PlayerDeathPanelBridge` 已经改为由 `UIManager` 在运行时动态创建，并通过 YooAsset 懒加载 `DeathPanel`；但 MainScene 和旧 GameScene UIManager 对象中仍残留场景级 Bridge 组件。
- 这些旧组件没有运行时加载器或 DeathPanel 引用，会在每帧执行死亡检测并产生批量报错。
- 已从 MainScene 和禁用的旧 GameScene UIManager 对象移除场景级 `PlayerDeathPanelBridge`，现在只由 UIManager 的 `EnsureDeathPanelBridge()` 创建唯一实例。
- 死亡状态同步中的空引用处理改为显式判断，避免面板尚未加载时访问无效引用。

验证：
- 已检查两个场景不再直接挂载 `PlayerDeathPanelBridge`。
- 需要在 Unity 重新导入场景后进入 Play Mode，验证死亡时只创建一个 DeathPanel Bridge。

## 2026-08-20 - V0 - 让 PackageUpdateConfig 按配置决定资源包

目标：
- 不再因为暂时没有内容的 `Prefab` 或 `Code` 包阻塞 YooAsset 启动。

改动：
- `AssetLauncher` 删除“`Code` 必须存在且必须位于最后”的硬编码校验。
- `PackageUpdateConfig.json` 中列出的包才会被初始化、请求版本和下载；未列出的包不会参与启动流程。
- 只有配置包含 `Code` 时才加载 `HotUpdate.dll` 和 AOT 元数据；未配置 `Code` 时跳过 HybridCLR DLL 加载。
- 配置了 `Code` 时会严格检查 DLL 和 AOT 元数据是否加载成功，避免静默进入半初始化状态。
- 当前配置收敛为实际使用的 `UIPrefab` 和 `Scene`，暂不初始化空的 `Prefab`、`Code` 包。

约定：
- `DefaultPackage` 只负责提供 `PackageUpdateConfig`，不需要把自己写入配置列表。
- 后续新增资源包时，只需先在 YooAsset 收集配置中创建对应包，再把包名写入 JSON；代码无需额外修改。

## 2026-08-20 - V0 - 修复 PackageUpdateConfig JSON 配置

问题：
- YooAsset 已经能够从 `DefaultPackage` 加载 `PackageUpdateConfig`，但 `JsonUtility` 报告 `JSON parse error: Invalid value`。

原因与修复：
- `PackageUpdateConfig.json` 的最后一个数组元素后多了逗号，违反 JSON 语法。
- 配置列表缺少启动流程要求的 `Code` 包；`AssetLauncher` 还会校验 `Code` 必须是最后一个包。
- 已恢复为 `UIPrefab`、`Prefab`、`Scene`、`Code` 四个包，并移除尾逗号。

验证要求：
- 修改配置后需要重新构建或重新生成 `DefaultPackage` 的 YooAsset 模拟清单，确保运行时读取到新文本。

## 2026-08-20 - V0 - MainScene 统一 UIManager 与 YooAsset 懒加载

目标：
- 将 `UIManager` 从游戏场景迁移到 `MainScene`，作为跨场景持久化的全局 UI 框架入口。
- 主界面的开始按钮通过 YooAsset 封装的异步场景 API 进入 `GameScene`。
- 低频 Overlay 面板不预先放在场景中，只在首次使用时从 `UIPrefab` 包加载并实例化。

改动：
- `UIManager` 使用单例和 `DontDestroyOnLoad`，自动创建持久化 Overlay Canvas，并统一管理属性升级、商店、死亡和暂停面板。
- `UiLazyViewLoader` 增加 YooAsset 异步预制体加载入口，首次创建后缓存实例，隐藏时复用，销毁时统一释放。
- `PlayerDeathPanelBridge` 改为由 UIManager 注入懒加载委托，玩家死亡时才加载 `DeathPanel`。
- 新增 `MainMenuStartButton`，点击后等待资源系统就绪，再调用 `YooAssetManager.LoadSceneAsync("Scene", "GameScene")`。
- `AssetLauncher` 暴露 `IsReady`，资源包初始化、版本检查或下载失败时停止启动流程；`GameRuntime` 程序集允许被游戏运行时代码引用。
- `AssetLauncher` 额外暴露 `IsFailed`，UIManager 和开始按钮在资源系统失败时停止等待并输出明确错误；场景加载失败也会记录 YooAsset 错误信息。
- `PackageUpdateConfig.json` 将 `UIPrefab` 加入默认启动包列表。
- `GameScene` 中旧 UIManager 保留为禁用对象，避免与 MainScene 产生重复单例；`GameHudView` 仍由 GameScene 自己管理。
- 场景切换时 UIManager 自动隐藏低频面板，避免返回主界面时残留商店、升级或暂停界面。
- UIManager 保留 MainScene 的 EventSystem，并在切换到 GameScene 后清理场景中重复的 EventSystem。

资源地址约定：
- `UIPrefab/UpgradeAttrPanel`
- `UIPrefab/UpgradeShopPanel`
- `UIPrefab/DeathPanel`
- `UIPrefab/PausePanel`

当前边界：
- 商店卡牌和 `SingleSlot` 预制体本轮仍由 UIManager Inspector 持有，后续可继续迁移到 YooAsset；面板本身已经完成 YooAsset 懒加载。

验证：
- 通过 `dotnet build ECSSurivours.sln --no-restore` 编译验证，0 个警告，0 个错误。
- Unity Play Mode 仍需验证主场景开始按钮、跨场景 UIManager 唯一性、面板首次加载/缓存复用和 GameHud 显示。

## 2026-08-19 - V0 - 为 BossOne 增加显示名称字段

目标：
- 为 `BossOneAuthoring` 增加可在 Inspector 配置的 Boss 名字，为后续 Boss 血条和 Boss 信息 UI 提供数据来源。

改动：
- 新增 `BossOneAuthoring.BossName` 字符串字段，默认值为 `BossOne`。
- `BossOneData` 新增 `FixedString64Bytes BossName`，Baker 将 Inspector 名称写入 Boss ECS 实体。
- `BossOneEnemy.prefab` 配置 `BossName: BossOne`。

验证：
- 已完成 Boss Authoring、Baker、预制体字段和 ECS 数据类型的静态检查。
- 尚未在 Unity 中重新烘焙并从实体读取 Boss 名称。

## 2026-08-19 - V0 - 接入波次开始 Notify HUD

目标：
- 在每个波次真正开始时显示波次开始提示，并在 2 秒后自动隐藏。
- 当前波次配置 Boss 时追加“高危Boss出现”提示。

改动：
- 新增 `NotifyViewModel`，保存通知文本和可见状态。
- 新增 `NotifyView`，绑定场景中的 `NotifyText`，只切换文本子对象显示状态，保留 Bridge 根节点激活。
- 新增 `NotifyBridge`，监听 `EnemyWaveState.CurrentWaveNumber` 变化，每个波次只触发一次通知。
- 普通波次显示“第N波次开始”；`BossCount > 0` 的波次显示“第N波次开始\\n高危Boss出现”。
- 通知持续 2 秒后自动隐藏，不销毁场景 UI。

验证：
- 已完成通知节点、脚本 GUID 和波次 Boss 配置读取的静态检查。
- 尚未在 Unity Play Mode 验证初始波次、后续切波和 Boss 波次的实际显示时长。

## 2026-08-19 - V0 - 修复 UI Bridge 停止 Play Mode 时的 EntityQuery 销毁异常

问题：
- 停止 Play Mode 时，Entities World 可能已经先于 `PlayerStatusBridge` 销毁；Bridge 再调用 `EntityQuery.Dispose()` 会访问已释放的内部数据，产生 `UnsafeParallelHashMap.Remove` 空引用异常。

修复：
- `PlayerStatusBridge` 和 `WaveStatusBridge` 只有在所属 World 仍为 `IsCreated` 时才主动释放查询。
- World 已经销毁时跳过重复 `Dispose`，交由 Entities 统一回收，并清空本地查询创建标记。

验证：
- 已完成两个 Bridge 的销毁路径静态检查。
- 已通过 `dotnet build ECSSurivours.sln --no-restore`，0 个警告、0 个错误。

## 2026-08-19 - V0 - 波次配置增加 Boss 生成数量

目标：
- 删除波次中旧的单一敌人预制体字段。
- 允许每个波次独立配置 Boss 预制体和 Boss 生成数量。

改动：
- 从 `EnemyWaveEntry` 删除单一 `EnemyPrefab` 字段。
- 新增 `BossPrefab` 和 `BossCount`；`BossCount` 为 0 时本波不生成 Boss。
- `EnemyCount` 继续表示普通敌人数量，普通敌人仍由 `EnemyOptions` 权重随机选择。
- ECS 波次状态新增 `RemainingBossesToSpawn`，波次结束必须同时生成完普通敌人和 Boss，并清空场上敌人。
- 生成顺序固定为先生成普通敌人，再生成本波配置数量的 Boss。
- WaveStatus 的剩余敌人数量同时包含未生成普通敌人、未生成 Boss 和场上存活敌人。
- 更新现有 `EnemyWaveConfig.asset`，将原单一敌人字段迁移为单项 `EnemyOptions`。

验证：
- 已完成脚本和现有波次资产的静态引用检查。
- 尚未在 Unity Inspector 配置 BossCount 并验证 Boss 生成顺序、数量和波次结束条件。

修复：
- 修正 `EnemyWaveConfig.asset` 第三波空 `EnemyOptions` 的 Unity YAML 格式，将其写为同一行的 `EnemyOptions: []`，解决资产解析错误。

## 2026-08-19 - V0 - 支持波次多敌人类型加权生成

目标：
- 允许同一个波次配置多个敌人预制体，并通过数字权重控制每次生成的随机概率。

改动：
- `EnemyWaveEntry` 新增 `EnemyOptions` 列表，每项包含敌人预制体和整数 `Weight`。
- `EnemyWaveAuthoring` 新增 `EnemyWaveSpawnOption` Buffer，将每个波次的候选敌人和权重烘焙到 ECS。
- `EnemyWaveDefinition` 保存当前波次在候选 Buffer 中的起始位置和数量。
- `EnemyWaveSystem` 每生成一个敌人时，按当前波次候选项的权重进行随机选择。
- 不改变本波敌人总数、生成间隔、最大存活数、持续时间和波次结束规则。

验证：
- 已通过 `dotnet build ECSSurivours.sln --no-restore`，0 个警告、0 个错误。
- 尚未在 Unity Inspector 配置多敌人权重并通过 Play Mode 统计实际生成分布。

## 2026-08-19 - V0 - 接入 WaveStatus HUD 数据同步

目标：
- 将 `GameHudView/WaveStatusView` 与波次 ECS 状态连接起来。
- 同步当前波次、波次剩余时间和剩余敌人数量。

改动：
- 新增 `WaveStatusViewModel`，保存波次编号、剩余敌人、剩余秒数、是否有倒计时、当前波次是否结束和整场波次是否结束。
- 新增 `WaveStatusView`，自动绑定 `WaveNumberText`、`WaveTimer` 和 `RemainEnemyText`。
- 新增 `WaveStatusBridge`，读取 `EnemyWaveState`、`EnemyWaveDefinition` 和场上存活敌人数量。
- 将 `WaveStatusBridge` 和 `WaveStatusView` 挂载到场景中的 `WaveStatusView` 对象。
- 剩余敌人显示为“本波尚未生成数量 + 场上未死亡敌人数量”，与波次提前结束规则保持一致。
- `WaveDuration` 大于 0 时显示向上取整的剩余秒数；`WaveDuration` 为 0 时显示“波次进行中”。
- 当前波次进入 `IsWaveEnded` 等待阶段时显示“波次结束”；`IsFinished` 用于区分整场波次全部完成。

验证：
- 已完成场景控件名称、脚本 GUID 和 ECS 数据引用的静态检查。
- 尚未在 Unity Play Mode 验证波次切换、敌人生成、击杀、超时清场和最后一波结束时的 HUD 更新。

## 2026-08-19 - V0 - 接入 PlayerStatus HUD 数据同步

目标：
- 将 `GameHudView/PlayerStatus` 与玩家 ECS 实体的生命、经验、等级和金币数据连接起来。
- 保留 `AvatarIcon` 作为后续多角色头像入口，本阶段不绑定头像数据。

改动：
- 新增 `PlayerStatusViewModel`，保存当前生命、最大生命、经验、下一级经验、等级和金币，并提供血条/经验条比例。
- 新增 `PlayerStatusView`，刷新 `HealthBarValueImage`、`ExperienceBarValueImage`、`LevelText` 和 `MoneyText`。
- 新增 `PlayerStatusBridge`，从玩家实体读取 `CharacterCurrentHp`、`CharacterMaxHp`、`PlayerExperience`、`PlayerLevelState` 和 `PlayerGold`，写入 ViewModel。
- 将 View 和 Bridge 挂载到 `GameScene` 的 `PlayerStatus` 对象；子控件暂时按既有对象名自动绑定。
- Bridge 使用 `TryGetSingletonEntity<PlayerTag>`，玩家实体尚未生成或数量异常时等待下一帧，避免 HUD 更新过程抛出单例查询异常。
- 修正 `GameScene` 根 `Canvas` 的 `RectTransform` 缩放为 `(1, 1, 1)`；原先的 `(0, 0, 0)` 会让整个 HUD 不可见。

验证：
- 已完成脚本、场景组件 GUID、子控件名称和 ECS 数据引用的静态检查。
- 已完成 Bridge 单例查询的异常边界静态检查。
- 已确认 Canvas、GameHudView 和 PlayerStatus 均处于激活状态，且 Canvas 缩放不会遮蔽 HUD。
- 尚未在 Unity Play Mode 验证血量变化、拾取经验/金币、升级和复活后的 UI 更新。

## 2026-08-19 - V0 - 新增道具卡类型与独立描述

目标：
- 将升级卡牌类型扩展为属性卡、武器卡和道具卡三类。
- 为道具卡预留独立描述字段，但暂不假设具体道具效果。

改动：
- `UpgradeCardEffectType` 新增 `Item = 2`。
- `UpgradeCardDefinition` 新增 `ItemDescription`，作为道具卡专用描述字段。
- `UpgradeCardPoolEntry` 和 `UpgradeCardOption` 增加对应的 ECS 运行时描述字段，并完成 Baker 和抽卡选项传递。
- 卡牌 UI 对 `Item` 类型优先显示 `ItemDescription`；为空时回退到通用 `Description`。
- 道具卡暂时不会执行具体效果，选择后保留为空操作，等待后续道具规则确定。

验证：
- 已完成卡牌类型、描述字段和 UI 显示链路的静态引用检查。
- 尚未在 Unity Inspector 创建 Item 卡资产并进行实际抽卡验证。
## 2026-08-15 - V0 - 武器基础描述占位符替换

- 新增 `CardDescriptionFormatter`，支持将 `{Key}` 占位符替换为指定数据。
- 基础武器描述使用卡牌 Baker 从 `WeaponAndBulletSO` 烘焙的冷却、索敌范围、子弹速度和伤害。
- 未识别的占位符保持原文，便于下一步处理武器升级描述。
- 当前只接入 `WeaponBaseDescription`，尚未替换 `WeaponUpgradeDescription` 中的前后数值。

## 2026-08-15 - V0 - 修复武器 ID 不一致导致的卡牌描述判断错误

- 卡牌资源和 `WeaponAndBulletSO` 已使用 `StraightBulletWeapon` 作为武器 ID。
- 修正武器注册表仍使用旧 ID `StraightBullet` 的问题。
- 新增 `WeaponIds.StraightBulletWeapon` 常量，并让注册表和默认武器 Baker 共用该常量。
- 修复 `HasWeapon` 无法找到处理器、导致已有武器仍显示基础描述的问题。

## 2026-08-15 - V0 - 武器卡基础/升级描述显示

- `UpgradeCardDefinition` 的 `WeaponBaseDescription` 和 `WeaponUpgradeDescription` 已加入 ECS 卡牌数据链。
- `CardWeaponBaseDes` 与 `CardWeaponUpDes` 根据卡牌类型和玩家是否拥有对应武器组件切换显示。
- 属性卡继续使用普通 `CardDescription`；武器卡隐藏普通描述，显示解锁描述或升级描述。
- 本阶段只显示 Inspector 中的原始描述文本，`{WeaponAttackDamage}` 等占位符替换留到下一步处理。

## 2026-08-15 - V0 - 泛化武器卡解锁与升级流程

- 新增泛型 `WeaponCardEffectHandler<TWeapon>`，统一处理武器组件的“已有则升级、没有则解锁”流程。
- `UpgradeExistingWeapon` 通过泛型组件读取和写回，不再直接依赖 `StraightBulletWeapon`。
- `UnlockWeapon` 通过具体处理器创建武器组件，通用流程负责添加组件和附属组件。
- `StraightBulletWeaponCardEffectHandler` 只保留直线子弹自己的字段升级、基础值初始化、Prefab 校验和冷却组件配置。
- 后续新增武器时，只需要继承泛型处理器、实现自己的组件创建和升级规则，再在注册表中绑定 `WeaponId`。

## 2026-08-15 - V0 - 武器卡统一解锁与升级

- 武器卡现在统一通过 `WeaponId` 分发，不再由 `CardEffect` 直接硬编码具体武器类型。
- 新增 `WeaponCardEffectRegistry` 与 `IWeaponCardEffectHandler`，每种武器独立处理自己的 ECS 组件初始化和局内升级。
- `StraightBullet` 卡在玩家没有 `StraightBulletWeapon` 时添加武器组件；已有该组件时直接修改当前运行时冷却、索敌范围、子弹速度和伤害。
- 首次解锁使用卡池中由 `WeaponAndBulletSO` 烘焙的基础值，再叠加本张卡的局内加成；重复抽取只修改实体运行时值，不修改 ScriptableObject。
- 修正 `StraightBulletWeaponLevel2.asset` 的 `WeaponId` 为 `StraightBullet`，使其与 `WeaponAndBulletSO` 的 ID 一致。

验证状态：
- 已完成静态代码检查和资源 ID 检查。
- Unity Play Mode 尚未验证；需要 Unity 重新导入新增脚本后测试首次解锁、重复升级和后续子弹参数。


## 2026-08-15 - V0 - 武器基础冷却与索敌范围配置化

- 将武器基础冷却和基础索敌范围加入 `WeaponAndBulletSO.WeaponBulletData`。
- `PlayerAuthoring` 不再保存重复的 `CoolDownTime` 和 `DetectionSize` Inspector 字段，默认直线子弹武器统一从 SO 初始化。
- 武器卡不再保存基础冷却和基础索敌范围，改为保存 `WeaponCooldownReduction` 与 `WeaponDetectionSizeBonus`。
- 卡牌 Baker 将 SO 基础冷却、基础索敌范围和局内卡牌加成一起烘焙到 ECS 卡池。
- 首次获得武器时使用“SO 基础值 + 本次卡牌加成”；同名武器卡直接修改 `StraightBulletWeapon` 的当前运行值。
- 冷却升级采用减少冷却时间的语义，始终限制为不小于 0；索敌范围升级采用增加范围的语义。

## 2026-08-15 - V0 - 统一武器卡基础值来源

- 移除武器卡 ScriptableObject 中重复的子弹基础速度和基础伤害字段。
- 移除武器卡对 Bullet Prefab 的重复引用；卡牌 Baker 根据 `WeaponId` 从玩家的 `WeaponAndBulletSO` 解析对应配置。
- `WeaponAndBulletSO` 的基础速度、基础伤害和子弹 Prefab 会被烘焙到 ECS 卡池中的运行时数据。
- 首次获得武器时使用烘焙的基础值加上卡牌加成；同名武器卡继续只修改玩家 Entity 上的运行时值。
- 这样 ScriptableObject 是基础模板唯一来源，卡牌资产只描述“获得哪把武器”和“本次升级增加多少”。

## 2026-08-15 - V0 - 武器卡接入升级流程

目标：
- 将武器卡接入现有的升级卡牌三选一流程。

实现：
- `UpgradeCardDefinition` 增加武器 ID和局内升级加成字段；基础配置不重复放入卡牌资产。
- `CardAuthoring` 在 Baker 阶段同时收集属性卡与武器卡，并根据 `WeaponId` 从 `WeaponAndBulletSO` 将子弹 Prefab 转换为 ECS `Entity`。
- `CardEffect` 统一分发属性卡和武器卡效果；当前支持 `StraightBullet`。
- 首次获得直线子弹武器时，给玩家 Entity 添加 `StraightBulletWeapon` 与冷却组件。
- 已有直线子弹武器时，只修改 Entity 上的运行时速度和伤害；不会修改 ScriptableObject。
- 选择系统先清空当前卡牌 Buffer 并更新选择状态，再执行可能添加组件的武器效果，避免结构变更后继续使用旧的 ECS 缓存句柄。
- 武器系统继续从 `StraightBulletWeapon` 向新生成的 `StraightBulletData` 写入运行参数，因此升级会作用于后续生成的子弹。
- `Player.prefab` 已绑定 `WeaponAndBulletSO`，并移除已废弃的旧武器字段，避免 Baker 空引用。
- 武器卡配置错误时输出明确警告；卡牌 UI 对武器卡提供专用默认名称和描述。

验证状态：
- 已完成代码和资源引用静态检查。
- 命令行构建仍被 Unity 旧的 `Assembly-CSharp.csproj` 阻断，该文件引用已删除的 `WeaponBulletManager.cs`；需要 Unity 重新导入脚本后再编译。
- 待在 Unity Play Mode 验证：首次获得、同名升级、后续子弹参数变化、属性卡回归和本轮三选一不重复。

## 2026-08-15 - 架构决策 - 武器配置、永久成长与局内状态分层

确定以下数据边界：

- 武器/子弹的 ScriptableObject 或 Inspector 配置只作为设计时基础模板，不保存玩家运行时成长，也不在游戏中被直接修改。
- 玩家永久成长（角色解锁、天赋等级、永久属性加成）单独作为存档数据保存；单机阶段可使用本地存档，后续联机阶段交给服务端或数据库。
- 玩家 Entity 上的武器组件保存本局实际运行值。对局开始时，使用“基础模板 + 永久成长”初始化；抽到同名武器卡后，直接修改该 Entity 上的运行时组件。
- 本局卡牌加成只存在于当前 ECS World，对局结束或重新开始时不写回 ScriptableObject，也不写入永久成长存档。

后续实现天赋树时必须遵守：

```text
对局初始值 = 武器基础模板 + 天赋树永久加成
局内当前值 = 对局初始值 + 本局卡牌加成
```

这样可以保证武器配置、永久成长和局内临时成长互不污染，并为未来本地存档和服务端持久化保留清晰边界。

## 2026-08-14 - V0 - 武器注入子弹运行参数

目标：
- 让直线子弹的移动速度和伤害由生成它的武器决定，为后续武器升级保留清晰的数据入口。

修改：
- `StraightBulletWeapon` 新增 `BulletMoveSpeed` 和 `BulletAttackDamage`。
- `StraightBulletWeaponSystem` 实例化子弹后，通过 ECB 写入该实例的 `BulletData`。
- `BulletAuthoring` 不再配置最终速度和伤害，只负责确保子弹实体拥有运行时所需的 `BulletData`。
- Player Prefab 保留原默认值：子弹速度 5、伤害 50。

验证：
- 已静态确认速度和伤害的数据流为 `PlayerAuthoring -> StraightBulletWeapon -> BulletData -> 子弹移动/命中系统`。
- 需要在 Unity Play Mode 验证生成子弹仍以速度 5 移动并对敌人造成 50 点伤害。

## 2026-08-14 - V0 - 拆分默认直线子弹武器模块

目标：
- 将玩家当前默认武器从玩家脚本中拆出，为后续多武器和武器卡接入建立组件化结构。

修改：
- 新增 `Assets/Scripts/Weapon/StraightBulletWeapon.cs`，集中定义直线子弹武器组件、冷却组件和攻击系统。
- `PlayerAuthoring` 只保留默认武器的 Inspector 配置与 Baker 烘焙入口，运行时攻击逻辑不再放在玩家脚本中。
- 武器系统只查询拥有 `StraightBulletWeapon`、`StraightBulletWeaponCooldown` 和 `PlayerTag` 的玩家实体；后续武器可以按同样模式独立添加组件和系统。

验证：
- 已静态确认旧的 `PlayerAttackData`、`PlayerCooldownExpirationTimestamp` 和 `PlayerAttackSystem` 无残留引用。
- 需要 Unity 重新导入新脚本后在 Play Mode 验证默认武器仍能索敌、发射和命中。

剩余风险：
- 当前 `Assembly-CSharp.csproj` 还是 Unity 重新生成前的旧文件列表，命令行编译暂时不会包含新脚本；Unity 编辑器重新导入后应自动更新项目文件。

## 2026-08-13 - V0 - 复活无敌与碰撞恢复

目标：
- 避免玩家复活后立即被敌人围堵，提供复活后的临时无敌和无碰撞窗口。

修改：
- `PlayerAuthoring.cs` 新增可配置的 `RespawnInvulnerabilityDuration`，默认 2 秒，并烘焙为 `PlayerInvulnerabilityState`。
- 玩家复活时设置无敌剩余时间，并创建独立的临时 `PhysicsCollider`；该 Collider 仅从碰撞过滤器移除 Enemy Layer，继续保留 Ground 和 Environment 碰撞。
- 无敌倒计时结束后，通过 ECB 将原始 `PhysicsCollider` 写回实体，恢复正常敌人碰撞。
- `ProcessDamageThisFrameSystem` 在玩家无敌期间清空伤害缓冲，不扣血、不触发死亡。
- `EnemyAttackJob` 额外检查无敌状态，避免处理接触攻击。
- `PlayerRespawnSystem` 通过 `ComponentLookup<PlayerInvulnerabilityState>` 读写无敌状态，避免超过 `SystemAPI.Query` 泛型参数数量限制。
- 修复无敌期间再次死亡的边界：死亡系统始终移除当前 Collider；若已保存原始 Collider，则不以临时副本覆盖它。
- 修复 `PlayerRespawnSystem` 只匹配已启用 `CharacterDead` 的查询问题；现在通过 `ComponentLookup` 读取死亡标记，使玩家复活后仍能进入无敌倒计时和 Collider 恢复分支。

验证：
- 已完成静态检查，确认复活流程、伤害结算和 Collider 恢复使用同一份无敌状态。
- 需要在 Unity Play Mode 验证复活后无敌期间受到攻击不掉血、敌人与玩家无碰撞、玩家保持地面支撑，以及无敌结束后碰撞和伤害恢复。

剩余风险：
- 当前无敌期间敌人不会处理接触攻击；无敌结束后恢复正常攻击。
- 如果无敌时长配置为 0，Collider 会在下一次 Simulation 更新中恢复。

## 2026-08-13 - V0 - 应用属性升级卡效果

目标：
- 让玩家选择属性卡后真正修改 ECS 玩家属性，完成升级卡牌从显示、选择到生效的最小闭环。

修改：
- `CardAuthoring.cs` 在消费选择前应用属性卡效果。
- `MoveSpeed` 修改 `CharacterMoveSpeed`。
- `PickupRange` 修改 `PlayerExpPickInfo.AttractionRadius`。
- `PickupSpeed` 修改 `PlayerExpPickInfo.AttractionSpeed`。
- `MaxHealth` 同时增加 `CharacterMaxHp` 和 `CharacterCurrentHp`，并将当前生命限制在新的最大生命范围内。
- 武器卡仍保留在 ScriptableObject 定义中，但暂不进入卡池，等待武器系统完成后接入。

验证：
- 已完成静态引用和数据流检查。
- 需要在 Unity Play Mode 验证四类属性卡选择后的数值变化，以及多次升级逐轮应用效果。

剩余风险：
- 当前无法通过命令行构建 Unity Assembly，仍需 Unity 编辑器重新导入和编译。
- 卡牌池当前允许随机抽到重复卡牌，暂未处理去重和卡牌等级上限。

## 2026-08-13 - V0 - 升级卡牌本轮无放回抽样

目标：
- 修复同一轮三选一卡牌可能重复出现的问题。

修改：
- `CardAuthoring.cs` 为每轮抽卡建立可用卡牌索引列表。
- 每次随机抽取后从索引列表移除该卡，后续抽取只在剩余卡牌中进行。
- 原始卡池不被修改，因此下一次升级仍会从完整卡池重新抽取。

验证：
- 已完成静态检查，卡池有 3 张卡时一轮三选一会分别抽到 3 张不同卡。
- 需要在 Unity Play Mode 验证三选一界面和多轮升级刷新行为。

剩余风险：
- 当前卡池仍可能在不同升级轮次重复抽到同一张卡；本次只限制同一轮内不重复。

## 2026-08-12 - V0 - 简化 UIManager 面板控制

目标：由升级系统直接调用 `UIManager` 单例控制升级面板，移除 UIManager 对 ECS 状态的轮询。

修改：`UIManager` 恢复为简洁的面板开关管理器；卡牌生成系统设置 `IsWaitingForSelection` 后调用 `ShowUpgradeCardPanel`，选择消费系统完成后调用 `HideUpgradeCardPanel`。打开方法负责刷新卡牌，关闭方法负责清理卡牌。

验证：需要在 Unity 中确认升级时面板打开并显示卡牌，点击后面板关闭；多级升级时下一轮仍能正常打开。

## 2026-08-12 - V0 - 由 UIManager 统一控制升级面板

目标：升级时通过 `UIManager` 打开整个 `UpgradeCardPanel`，选择完成后由 `UIManager` 关闭面板。

修改：`UIManager` 轮询玩家 `PlayerUpgradeChoiceState.IsWaitingForSelection`，状态从 false 变为 true 时刷新卡牌并调用 `ShowUpgradeCardPanel`；状态从 true 变为 false 时清理卡牌并调用 `HideUpgradeCardPanel`。`UpgradeCardPanelView` 不再自行轮询 ECS，只提供 `RefreshCardsFromEcs` 和 `ClearAndHide` 给管理器调用。

验证：需要在 Unity 中确保 `UIManager.upgradeCardPanelView` 已绑定，升级时面板显示三张卡，选择后面板隐藏，下一次升级可再次打开。

## 2026-08-12 - V0 - 升级时显示卡牌面板

目标：玩家进入等待升级选择状态时显示完整 `UpgradeCardPanel`，选择结束后隐藏面板。

修改：`UpgradeCardPanelView` 使用 `CanvasGroup` 控制整个面板的透明度、交互和射线；自动查找名为 `CardContainer` 的子物体；增加卡牌容器和卡牌预制体未绑定时的错误提示。脚本保持启用，以便继续检测下一次升级。

验证：需要在 `UpgradeCardPanel` 挂载脚本并绑定 `UpgradeCardView.prefab`，升级后确认面板背景和三张卡同时出现，选择后完整隐藏。

## 2026-08-12 - V0 - 修复 UI EntityManager API 兼容性

问题：Unity Entities 1.3 中 `EntityManager` 没有 `IsCreated` 属性，导致 `UpgradeCardPanelView` 编译失败。

修改：改为保存 `World` 实例，并使用 `World.IsCreated` 判断 ECS 世界是否有效，再访问 `EntityManager` 和释放查询。

验证：需要重新编译 Unity 脚本，确认不再出现 `EntityManager.IsCreated` 编译错误。

## 2026-08-12 - V0 - 升级卡牌 UI 动态创建基础

目标：使用 `UpgradeCardView` 预制体动态显示当前三选一卡牌，并通过 `IPointerClickHandler` 提交玩家选择索引。

修改：新增 `UpgradeCardView.cs` 和 `UpgradeCardPanelView.cs`。卡牌预制体负责显示文本和点击回调，面板从玩家实体读取 `UpgradeCardOption` 动态创建卡牌，并将点击索引写入 `PlayerUpgradeChoiceState.SelectedIndex`；SO 的名称和描述会在 Baker 阶段写入 ECS 选项。UI 不直接修改玩家属性或升级次数。

验证：需要将脚本挂到 `UpgradeCardView.prefab` 和场景 `UpgradeCardPanel`，绑定卡牌容器、卡牌预制体及 TextMeshPro 文本引用，然后在升级时确认三张卡动态出现并可点击。

## 2026-08-12 - V0 - 多次升级逐轮三选一

目标：玩家一次获得多级经验时，每一级单独抽取三张卡，玩家选择一张后才进入下一轮。

修改：`PlayerUpgradeChoiceState` 增加 `SelectedIndex`；卡牌生成系统每次从 SO 卡池抽取最多三张并进入等待状态；新增 `PlayerUpgradeSelectionSystem`，验证选择索引后消费一次 `PendingSelections`、清空当前选项并允许下一轮生成。当前只消费选择，不应用具体属性效果。

验证：需要在 Unity Play Mode 或调试器中模拟 `PendingSelections = 2`，确认第一轮选择完成后才生成第二组三选一。

## 2026-08-12 - V0 - CardAuthoring 适配属性卡 SO

目标：让 `CardAuthoring` 使用 Inspector 中配置的属性卡 ScriptableObject，而不是硬编码枚举选项。

修改：新增 `UpgradeCardPoolEntry`，在 Baker 阶段将 `UpgradeCards` 中的属性卡转换为 ECS 动态缓冲区；当前选项生成系统从卡牌池读取最多三张属性卡，并保留卡牌 ID、属性类型和加成数值。武器卡暂时跳过，待武器系统完成后接入。

验证：需要将属性卡 SO 拖入玩家 `CardAuthoring.UpgradeCards` 列表，进入 Play Mode 后确认升级选项来自 SO 的属性类型和数值。

## 2026-08-12 - V0 - 建立 ScriptableObject 卡牌定义

目标：允许通过 Unity Inspector 创建和维护升级卡牌资源，卡牌既可以配置玩家属性加成，也可以配置武器。

修改：新增 `UpgradeCardDefinition.cs`，定义卡牌基础信息、效果类型、属性类型、属性数值和武器预制体引用；`CardAuthoring` 增加 `List<UpgradeCardDefinition>`，作为后续卡池配置入口。当前只完成资源定义，不应用卡牌效果。

验证：需要在 Unity 中通过 `Create > ECS Survivors > Upgrade Card` 创建卡牌资源，并将其添加到玩家的 `CardAuthoring.UpgradeCards` 列表中。

## 2026-08-12 - V0 - 建立升级卡牌数据层

目标：为后续卡牌 UI 和选择输入提供稳定的 ECS 数据入口。

修改：增加 `UpgradeCardOption`、`PlayerUpgradeChoiceState`；玩家实体增加升级选项动态缓冲区；新增 `PlayerUpgradeOptionGenerationSystem`，在存在待处理升级时生成固定的三选一选项。目前只生成数据，不应用升级效果。

验证：需要在 Unity Play Mode 或 Entities 调试器中确认升级后玩家拥有三个选项，且未选择前不会重复生成或减少待处理次数。

## 2026-08-12 - V0 - 建立升级选择状态

目标：将经验等级系统产生的升级事件转换为独立的待选择状态，为后续卡牌选择 UI 提供稳定数据入口。

修改：新增 `PlayerUpgradeState` 和 `PlayerUpgradeStateSystem`；系统读取 `PlayerLevelUpEvent.PendingCount`，累加到 `PendingSelections` 后清零并禁用原事件。当前不暂停移动和攻击，避免卡牌 UI 完成前锁死游戏流程。

验证：需要在 Unity Play Mode 中确认升级后 `PendingSelections` 增加，原升级事件被消费且不重复累加。

## 2026-08-12 - V0 - 稳定化升级待处理事件

问题：`PlayerLevelUpEvent` 每帧先禁用，升级事件只存在一个帧，后续卡牌系统可能错过升级。

修改：升级事件增加 `PendingCount`，升级时累加待处理次数并持续启用；后续卡牌系统消费完成后再将计数清零并禁用组件。

验证：需要在 Unity Play Mode 中确认升级后事件保持启用，连续跨多个等级时 `PendingCount` 与升级次数一致。

## 2026-08-12 - V0 - 修复升级后经验未扣除

问题：玩家升级后只提高了下一级经验阈值，`PlayerExperience` 保留累计总经验，导致后续等级比预期更早提升。

修改：`PlayerLevelSystem` 每次升级时从当前经验中扣除本级所需经验；超过阈值的部分继续保留，支持单个经验球或同一帧多次拾取产生的溢出经验。

验证：以首次升级需要 5、每级额外增加 5 为例，吃掉 5 经验后升至 2 级且当前经验为 0；之后需要累计 10 经验才能升至 3 级。

## 2026-08-12 - V0 - 经验等级基础系统

目标：在经验拾取闭环之上增加可扩展的等级进度，不加入卡牌 UI 和具体升级效果。

修改：在 `ExperienceAndGoldPickupAuthoring.cs` 中增加 `PlayerLevelState` 和 `PlayerLevelUpEvent`；经验拾取系统只负责累计 `PlayerExperience`，新增 `PlayerLevelSystem` 根据经验阈值提升等级并发出升级事件。

验证：需要在 Unity Play Mode 中确认经验达到阈值后等级增加，升级事件只在升级帧启用，并且玩家死亡时不会升级。

## 2026-08-12 - V0 - 经验球吸附与拾取基础闭环

目标：让玩家在存活状态下靠近经验球时，经验球自动吸附并在进入拾取范围后增加玩家经验。

修改：新增 `ExperiencePickupSystem.cs`，增加 `PlayerExperience` 组件、经验球吸附、拾取和销毁逻辑；经验球生成时补充禁用状态的 `DestroyEntityFlag`。

验证：需要在 Unity Play Mode 中确认经验球进入吸附范围后移动到玩家，拾取后经验值增加且经验球被销毁；玩家死亡时不吸附经验球。

## 2026-08-12 - V0 - 修复经验球生成缩放

目标：让经验球实例保持 `ExpBall.prefab` 自身的缩放和旋转，不继承敌人的缩放。

修改：`ExperienceDropSpawnSystem` 改为读取 `ExpBallPrefab` 的 `LocalTransform`，只替换生成位置，再写入实例。

原因：之前直接复制敌人的完整 `LocalTransform`，会覆盖经验球预制体原有的 Position、Rotation 和 Scale。

验证：需要在 Unity Play Mode 中确认不同缩放的敌人死亡后，生成的经验球大小始终与 `ExpBall.prefab` 一致。

## 2026-08-12 - V0 - 经验掉落第一步

目标：让敌人在死亡后生成一个 `ExpBall` 经验球，暂时不处理吸附、拾取和升级。

改动：新增 `ExperienceAndGoldAuthoring.cs`、敌人经验球配置和 `ExperienceDropSpawnSystem`。

验证：需要 Unity 重新烘焙敌人 Prefab，并确认敌人死亡后生成经验球且只生成一次。

修复：将经验字段从 `EnemyAttackData` 中移除，攻击组件只保留攻击伤害和冷却；经验数据统一使用现有命名 `EnemyExperienceDropData.ExpBallPrefab` 与 `ExpValue`。同时修复一次性生成标记的 Enableable Component 查询过滤问题。

## 2026-08-11 - V0 - 修复消融完成后的非玩家实体销毁

问题：消融系统在子渲染实体上调用 `DestroyEntityFlag`，但子实体没有该组件，导致 `SetComponentEnabled` 抛出异常。

修改：将非玩家判断和销毁标记设置移动到角色根实体的消融循环中；子实体只同步 `CharacterDissolveAmount`。销毁前增加 `HasComponent<DestroyEntityFlag>` 检查。

结果：怪物根实体消融完成后销毁整个 LinkedEntityGroup，玩家根实体不设置销毁标记并继续走复活流程。

补充修复：销毁标记改为通过带有 `DestroyEntityFlag` 的根实体查询直接写入，避免 `HasComponent` 检查与 `SetComponentEnabled` 之间出现实体状态不一致。

编译修复：整理 `CharacterDissolveSystem` 中被旧注释吞掉的 `foreach` 起始行，恢复正确的 C# 代码结构。

重写：完整重建 `CharacterDissolveSystem.cs`，拆分为根实体进度更新、非玩家销毁标记和子渲染实体同步三个步骤，移除损坏的旧代码结构。

修复敌人消融：将 `Enemy.prefab` 的身体和 `EyeCube` 材质替换为 `CharacterDissolve1`，并重写 `DestroyEntitySystem`，使用 `LinkedEntityGroup` 销毁根实体及所有子实体。

修复玩家子实体消融：重写 `CharacterDissolveChildInitializationSystem`，同时扫描 `LinkedEntityGroup` 和 `Child` 缓冲区，为玩家身体、眼睛等实际渲染子实体添加消融值和根实体归属组件。

验收：Unity Play Mode 已验证敌人先消融后整体销毁、玩家及子实体消融后复活恢复，当前死亡与消融闭环通过。

## 2026-08-11 - V0 - Shader Graph DOTS instance property fix

Issue: CharacterDissolveAmount was updated by ECS, but the player visual did not dissolve.

Cause: the Shader Graph _DissolveAmount property was not declared as Hybrid Per Instance, so Entities Graphics could not read the per-entity value.

Change: CharacterDissolve.shadergraph now declares DissolveAmount as Hybrid Per Instance.

Verification: Unity must reimport the Shader Graph, then Play Mode must verify dissolve on death and reset on respawn.

> 本文件以追加方式记录每次代码修改、设计决策、验证结果、问题和阶段总结。
>
> 每次请求“总结进度”、完成一个模块、修改架构或修复问题时，都要新增一条记录。`Development_Status.md` 记录当前事实，本文件记录演进过程和原因。

## 记录格式

```markdown
## YYYY-MM-DD - Vx - 简短标题

目标：

改动：
- 文件或模块：具体改动

验证：
- 已运行的测试、Unity 编辑器验证或未能验证的原因

风险/待办：
- 剩余问题和下一步
```

---

## 2026-08-10 - 项目规划 - 需求与版本路线确定

目标：

- 明确秋招作品的游戏范围、ECS 目标和联机演进路线。

改动：

- 创建 `Project_Requirements_Interview.md`，收集玩法、网络、服务端、性能和展示要求。
- 创建 `Project_Blueprint.md`，定义 V0 单机、V1 双人房间联机、V2 同步与持久化增强、V3 完整作品版。
- 创建 `Development_Status.md`，作为当前版本、待办和已知问题的事实来源。
- 记录决策：第一版最多两人、房间制、单进程本机 Fantasy Server、30 Hz 服务端 Tick、服务器权威、客户端本地移动预测和远端插值。

验证：

- 需求访谈和第二轮技术决策已由项目负责人确认。

风险/待办：

- V0 玩法还未完整闭环。
- MongoDB、房间、Fantasy 接入和同步系统在 V1/V2 才开始实现。

---

## 2026-08-10 - V0 - 基础战斗系统首轮整理

目标：

- 修正当前玩家、敌人、子弹和伤害链路中的明显基础问题。

改动：

- `CharacterAuthoring.cs`：明确角色移动在物理模拟前更新，伤害结算在物理模拟后更新。
- `BulletAuthoring.cs`：子弹移动改为使用 `SystemAPI.Time.DeltaTime`，避免直接依赖 `Time.deltaTime`。
- `Enemy.prefab`：将 `AttackDamageValue` 从 0 调整为 10。

验证：

- 已检查系统属性和 Prefab 序列化字段。
- `dotnet build Assembly-CSharp.csproj --no-restore` 未能完成，因为 Unity 尚未生成 `Temp/obj/Assembly-CSharp/project.assets.json`；需要在 Unity 编辑器重新导入并进入 Play Mode 验证。

风险/待办：

- 玩家死亡、复活、经验、升级、掉落、波次和结算尚未实现。
- 当前 `PlayerTag` 仍假设单个玩家，这是 V0 可接受的限制，V1 需要重构为网络玩家 ID 映射。

---

## 2026-08-10 - V0 - 玩家死亡与基础复活

目标：

- 让玩家生命归零后进入可观察的死亡状态，而不是直接销毁玩家实体。

改动：

- `CharacterAuthoring.cs`：新增可启用的 `CharacterDead` 状态组件；玩家死亡时启用该状态，非玩家实体仍启用销毁标记。
- `CharacterAuthoring.cs`：死亡状态下停止角色移动。
- `PlayerAuthoring.cs`：新增 `PlayerRespawnState`，记录复活计时、复活延迟和初始位置。
- `PlayerAuthoring.cs`：死亡状态下停止玩家攻击，3 秒后恢复位置、生命和移动能力。
- `EnemyAuthoring.cs`：敌人不再追踪死亡角色，也不再对死亡玩家重复造成伤害。

验证：

- 已完成静态引用检查，确认玩家、敌人、移动和攻击系统都引用了 `CharacterDead`。
- Unity 编辑器运行验证尚未完成；当前环境无法通过命令行构建 Unity Assembly，因为缺少 Unity 生成的资产缓存。

风险/待办：

- 当前复活是基础原型，尚未接入复活次数、队友复活、单人等待、死亡 UI 和无敌时间。
- 需要在 Unity Play Mode 中验证启用组件查询、PhysicsVelocity 清零和复活位置。
- 下一步实现经验掉落、拾取和等级成长。

---

## 2026-08-10 - V0 - 统一死亡处理系统

目标：

- 让玩家和敌人共用 `CharacterDead`，但由统一系统决定死亡后的生命周期动作。

改动：

- `CharacterAuthoring.cs`：新增可启用的 `CharacterDeathHandled`，并让伤害系统只设置 `CharacterDead`。
- 新增 `CharacterDeathSystem.cs`：添加 `CharacterDeathResolutionSystem`，保证死亡后果只处理一次。
- 玩家死亡：保留实体和网络身份，交给复活系统处理。
- 敌人死亡：先完成死亡处理入口，再启用 `DestroyEntityFlag` 交给统一销毁系统。
- `PlayerAuthoring.cs`：复活时清理 `CharacterDeathHandled`，允许下一次死亡重新处理。

验证：

- 已完成静态引用检查，确认伤害系统不再直接区分并销毁敌人，死亡解析集中到新系统。
- Unity Play Mode 尚未验证；命令行无法构建 Unity Assembly，因为缺少 Unity 生成的资产缓存。

风险/待办：

- 敌人死亡解析目前还没有接入经验掉落、击杀统计和死亡表现；下一步可在该系统中接入死亡产出。
- 需要验证 `EnabledRefRW` 查询对启用/禁用状态组件的行为是否符合 Entities 1.3.10 预期。

---

## 2026-08-10 - 文档 - 补充 V2/V3 状态清单

目标：

- 让 `Development_Status.md` 对 V0 到 V3 都提供可勾选的推进清单。

改动：

- 增加 V2 账号、MongoDB、房间增强、断线重连、预测校正、回滚评估、网络测试和性能优化待办。
- 增加 V3 四人合作、自动匹配、内容扩展、高级同步、部署、测试和求职展示待办。
- 保持状态清单与 `Project_Blueprint.md` 中的版本边界和验收条件对应。

验证：

- 已检查 V2/V3 条目均已写入 `Development_Status.md`，并按功能领域分组。

风险/待办：

- 各版本的实际完成时间仍取决于 V0/V1 的开发速度和 Unity/Fantasy 集成验证结果。
---

## 2026-08-10 - V0 - 修复角色死亡处理与玩家复活

目标：
- 修复敌人死亡后未销毁。
- 修复玩家死亡后未在 3 秒后复活。

改动：
- `CharacterDeathResolutionSystem` 仅查询已启用的 `CharacterDead`，再通过 `ComponentLookup` 设置 `CharacterDeathHandled` 和 `DestroyEntityFlag`。
- `PlayerRespawnSystem` 仅以已启用的 `CharacterDead` 作为查询入口，复活时按实体关闭 `CharacterDeathHandled` 并关闭 `CharacterDead`。

根因：
- `CharacterDeathHandled` 和 `DestroyEntityFlag` 初始为禁用状态，把它们放进查询会使死亡实体被 Enableable Component 查询过滤掉。

验证：
- 已完成静态引用检查。
- 尚未在 Unity Play Mode 验证，需确认敌人销毁、玩家 3 秒复活及复活后可再次死亡。

风险/待办：
- Unity 命令行构建仍受缺失的 `Temp/obj/Assembly-CSharp/project.assets.json` 限制，最终编译和运行行为以 Unity 编辑器验证为准。
---

## 2026-08-11 - V0 - 死亡玩家退出敌人索敌

目标：
- 玩家死亡后不再成为敌人的移动目标，避免敌人持续追踪尸体。

改动：
- `EnemyMoveToPlayerSystem` 检查玩家的 `CharacterDead` 启用状态。
- `EnemyMoveToPlayerJob` 在玩家死亡时将敌人移动方向清零。

验证：
- 已完成静态引用检查。
- 尚未在 Unity Play Mode 验证，需要观察玩家死亡后敌人是否停止追踪。

下一步：
- 研究并实现死亡角色的 Unity Physics 碰撞排除。
- 再接入玩家死亡时的 Shader 消融表现。
---

## 2026-08-11 - V0 - 保留敌人死亡前移动方向

目标：
- 玩家死亡后，敌人沿用最后一次追踪方向继续移动，而不是立即停下。

改动：
- `EnemyMoveToPlayerJob` 在玩家死亡时直接返回，不覆盖敌人已有的 `CharacterMoveDirection`。
- 玩家复活后，系统继续计算新的追踪方向。

验证：
- 已完成静态检查。
- 尚未在 Unity Play Mode 验证死亡、继续前进和复活后重新追踪的完整过程。
---

## 2026-08-11 - V0 - 死亡角色退出物理碰撞

目标：
- 玩家死亡后保留实体和视觉对象，但不再参与 Unity Physics 碰撞。
- 玩家复活时恢复原有碰撞体。

改动：
- `CharacterAuthoring.cs` 新增 `CharacterCollisionState`，用于保存角色原始 `PhysicsCollider`。
- `CharacterDeathSystem.cs` 在死亡处理时保存并通过 ECB 移除 `PhysicsCollider`。
- `PlayerRespawnSystem` 在复活时通过 ECB 恢复保存的 `PhysicsCollider`。
- 没有直接修改共享 Collider 的碰撞过滤器，避免影响同一 Prefab 生成的其他实体。

验证：
- 已完成静态引用检查。
- 尚未在 Unity Play Mode 验证死亡后的碰撞、复活后的碰撞恢复，以及复活时序。
---

## 2026-08-11 - 文档 - 建立代码规范

目标：
- 固化代码注释、解耦、可读性和维护性要求，作为后续代码生成和修改的共同约束。

改动：
- 新增 `Doc/Code_Standards.md`。
- 记录中文新增注释、保留已有注释、适当拆分模块、降低耦合和保持简单易懂等规则。
- 补充 Unity ECS、Enableable Component、ECB、系统顺序、物理、表现和联机兼容性约定。

验证：
- 已检查规范文档覆盖用户提出的四项要求。
---

## 2026-08-11 - V2 规划 - 自定义 Shader 消融适配

目标：
- 记录后续替换美术资源后，对自定义角色 Shader 实现死亡消融效果的工作范围。

规划：
- 当前 V0 使用简单 Shader Graph 验证死亡消融流程。
- 后续美术资源替换时，优先检查是否有 Shader 源码。
- 有源码时在原 Shader 中加入消融裁剪和边缘发光逻辑。
- 没有源码时制作独立的消融 Shader 变体。
- 最终将消融参数接入 ECS/Entities Graphics。

状态：
- 已记录为 V2 待执行内容，等待后续指令。
---

## 2026-08-11 - V0 - ECS 驱动玩家死亡消融

目标：
- 将已经验证的 `CharacterDissolve1` Shader Graph 接入角色死亡状态。

改动：
- `CharacterAuthoring.cs` 新增带有 `[MaterialProperty("_DissolveAmount")]` 的 `CharacterDissolveAmount` 组件。
- 新增 `CharacterDissolveState` 保存消融计时和持续时间，默认消融时长为 0.8 秒。
- 新增 `CharacterDissolveSystem`，角色死亡时将消融进度从 0 推进到 1，角色存活时恢复为 0。
- 保持死亡处理、碰撞处理和材质表现职责分离。

验证：
- 已完成静态引用检查。
- 尚未在 Unity Play Mode 验证 Entities Graphics 是否正确驱动 `_DissolveAmount`，需要观察玩家死亡时材质是否自动消融、复活时是否恢复。
---

## 2026-08-11 - V0 - 同步角色子渲染实体消融

目标：
- 确保角色身体、眼睛和其他子 Renderer 使用同一消融进度。

改动：
- `CharacterAuthoring` 烘焙角色下所有子 Renderer 对应的渲染实体。
- 为子渲染实体添加 `CharacterDissolveAmount` 和 `CharacterDissolveOwner`。
- `CharacterDissolveSystem` 先计算角色根实体的消融进度，再同步到所有子渲染实体。
- 根实体使用 `WithPresent<CharacterDead>()`，确保复活后仍会执行显示状态重置。

验证：
- 已完成静态引用检查。
- 尚未在 Unity Play Mode 验证身体、眼睛和未来新增子 Renderer 是否全部同步消融。
---

## 2026-08-11 - V0 - 修复物理事件访问缺失伤害缓冲区

问题：
- 启动游戏后，敌人攻击和子弹攻击的 Burst Job 报告目标实体没有 `DamageThisFrame` 组件。

原因：
- 物理碰撞事件中的实体不一定是拥有完整角色数据的根实体，也可能是子实体、已移除 Collider 的实体或其他物理实体。
- 两个攻击 Job 直接使用 `BufferLookup[entity]`，没有先检查目标是否拥有伤害缓冲区。

改动：
- `BulletAttackJob` 写入伤害前检查 `DamageBufferLookup.HasBuffer(enemyEntity)`。
- `BulletAttackJob` 设置子弹销毁前检查 `DestroyEntityFlagLookup.HasComponent(bulletEntity)`。
- `EnemyAttackJob` 写入玩家伤害前检查冷却组件和 `DamageThisFrame` 缓冲区。

验证：
- 已完成静态引用检查。
- 尚未在 Unity Play Mode 复测敌人攻击、子弹命中、玩家死亡和复活流程。
---

## 2026-08-11 - V0 - 修复 Baker 跨实体添加组件错误

问题：
- `CharacterAuthoring.Baker` 给 Player 和 Enemy 的子渲染实体添加组件时，报错实体不属于当前 authoring component。

原因：
- Unity Entities 1.3 的 Baker 只能修改当前 Baker 拥有的实体，不能直接修改子 GameObject Baker 生成的实体。

改动：
- 移除 CharacterAuthoring.Baker 中跨实体调用 `AddComponent` 的逻辑。
- 新增 `CharacterDissolveChildInitializationSystem`，运行时通过 `LinkedEntityGroup` 找到子渲染实体。
- 使用 ECB 给拥有 `MaterialMeshInfo` 的子渲染实体添加消融属性和根实体归属组件。

验证：
- 已完成静态引用检查。
- 需要重新触发 SubScene 烘焙并在 Unity Play Mode 验证 Player、Enemy 不再出现 Baker 异常。
---

## 2026-08-11 - V0 - 修复玩家消融材质未保存

问题：
- ECS 消融进度正常更新，但玩家视觉没有发生消融。

原因：
- `Player.prefab` 的身体和 `EyeCube` 仍然引用默认材质 GUID，没有引用 `CharacterDissolve1`。
- 渲染材质没有 `_DissolveAmount` 属性时，Entities Graphics 的材质属性更新不会产生视觉效果。

改动：
- 将 `Player.prefab` 身体和 `EyeCube` 的材质引用改为 `CharacterDissolve1`。
- 未修改 ECS 消融计算和子实体同步逻辑。

验证：
- 已确认 Prefab 中两个材质槽都指向 `CharacterDissolve1` 的材质 GUID。
- 需要重新烘焙 SubScene 并在 Play Mode 验证死亡消融。
## 2026-08-15 - V0 - Weapon upgrade description Old/New preview

- `WeaponCardEffectRegistry` now calculates upgrade description values from the current weapon component and a copied, upgraded component value.
- `Old` placeholders use the entity's current runtime values; `New` placeholders use the card result without modifying the entity during UI refresh.
- `UpgradeCardPanelView` uses `CardDescriptionReplace` for both base and upgrade descriptions.
- Standardized upgrade placeholders to `WeaponAttackDamageOld/New`, `WeaponBulletSpeedOld/New`, `WeaponCooldownOld/New`, and `WeaponDetectionSizeOld/New`.
- Missing placeholders remain unchanged, so a weapon description can omit fields such as detection size safely.
## 2026-08-15 - 架构约定 - 武器卡基础描述与升级描述的扩展方式

- 武器卡第一次获得时，`WeaponBaseDescription` 使用 `WeaponAndBulletSO` 经 Baker 烘焙到 `UpgradeCardOption` 的基础值进行替换。
- 现有通用基础占位符（伤害、子弹速度、冷却、索敌范围）只需要在卡牌描述中填写，不需要为每种武器重复编写解锁流程。
- 如果新增基础字段，必须同时补充 SO 数据来源、Baker/ECS 卡牌字段和 `CardDescriptionReplace` 的占位符映射，不能只修改文字模板。
- 武器卡升级时，必须为每种武器实现对应的 `WeaponCardEffectHandler<TWeapon>` 子类，定义组件创建、局内升级规则、Old/New 描述值和必要的附属组件。
- 新武器处理器还必须在 `WeaponCardEffectRegistry` 中绑定对应的 `WeaponId`；通用父类负责解锁/升级流程，子类只负责武器特有规则。
- 后续重构武器卡系统时必须保留这条数据边界：基础描述来自 SO，升级描述来自实体当前值与升级副本，预览阶段不能修改实体。
## 2026-08-15 - V0 - CircleBullet 环绕武器第一阶段

- 新增 `CircleBulletWeapon` 运行时组件，保存伤害、环绕旋转速度、环绕距离和环绕数量。
- 新增 `CircleBulletOrbit` 和环绕物引用 Buffer，支持一个玩家生成多个环绕物，并在数量变化时重新均匀分布。
- 新增 `CircleBulletAuthoring`，将 `CircleBullet` 预制体转换为 ECS 环绕物实体。
- `CircleBulletWeaponSystem` 负责生成和删除环绕物；`CircleBulletOrbitSystem` 负责每帧围绕玩家更新位置和旋转。
- `WeaponAndBulletSO`、卡牌 Baker、卡牌描述替换和 `WeaponCardEffectRegistry` 已接入环绕武器基础值与升级值。
- 新增 `CircleBulletWeapon` 卡牌资源，首次抽取解锁环绕武器，重复抽取可增加伤害、旋转速度和环绕数量。
- 当前阶段只验证解锁、生成、距离、旋转和数量变化；环绕物伤害及每个环绕物对同一敌人的 0.5 秒独立冷却留到下一阶段。
- Unity 命令行编译仍受缺少 `Temp/obj/Assembly-CSharp/project.assets.json` 阻断，需要在 Unity 编辑器重新导入脚本后验证。
## 2026-08-15 - V0 - 修复 CircleBullet 环绕更新顺序

- 发现环绕物能够生成但位置不随时间变化。
- `CircleBulletWeaponSystem` 和 `CircleBulletOrbitSystem` 增加 `UpdateBefore(typeof(PhysicsSystemGroup))`，保证环绕位置在物理世界更新前写入。
- 后续修改代码时保留用户已有的特性配置、函数签名和排版，只有在确实影响功能时才调整。

## 2026-08-15 - V0 - 修复 CircleBullet 角度被每帧重置

- 根因：`CircleBulletWeaponSystem` 每帧都把环绕物的 `Angle` 写回均匀分布角度，覆盖了 `CircleBulletOrbitSystem` 上一帧累加的旋转角度。
- 修改：只有环绕数量变化、引用失效或环绕物被删除时才重新均匀分配角度；正常帧保留角度累加结果。
- Unity 编辑器中重新导入脚本并进入 Play Mode 后，应确认环绕物会持续围绕玩家旋转。

## 2026-08-15 - V0 - 玩家默认添加环绕武器

- `PlayerAuthoring.Baker` 在默认武器区域读取 `WeaponAndBulletSO` 中的 `CircleBulletWeapon` 配置。
- Baker 为玩家添加 `CircleBulletWeapon` 和 `CircleBulletWeaponOrbitReference` Buffer，环绕物实例由运行时系统生成。
- 默认环绕武器的伤害、旋转速度、环绕距离和数量均来自 SO 配置。

## 2026-08-15 - V0 - CircleBullet 触发伤害

- 新增 `CircleBulletAttackSystem`，在 Unity Physics 触发事件中识别环绕物与敌人的接触。
- 环绕物命中敌人后向敌人的 `DamageThisFrame` Buffer 写入伤害，环绕物本身不会被销毁。
- 每个环绕物通过自己的 `CircleBulletTargetCooldown` Buffer 记录目标敌人，单个环绕物对同一敌人的伤害冷却为 0.5 秒。
- 修复冷却 Buffer 遍历时直接修改 `foreach` 迭代变量导致的 `CS1654`，改为复制到可写的局部 Buffer 后再更新。
- 修复 `CircleBullet.prefab` 使用 Layer 0 导致无法与敌人 Layer 7 产生物理触发事件的问题，改为与直线子弹一致的 Layer 12。
- Unity Play Mode 已验证环绕物可以对敌人造成伤害；下一步验证同一环绕物对同一敌人的 0.5 秒独立冷却，以及多个环绕物同时命中时的独立计算。

## 2026-08-16 - 架构改造 - 武器与卡牌配置类型化（第 1-3 步）

- 将 `WeaponAndBulletSO` 从包含所有武器字段的列表改为武器配置资产注册表。
- 新增 `StraightBulletWeaponDefinitionSO` 和 `CircleBulletWeaponDefinitionSO`，每种武器只保留自己的基础配置字段。
- 将 `UpgradeCardDefinition` 的武器升级字段改为 `WeaponDefinitionSO` 和 `WeaponUpgradeDefinitionSO` 引用。
- 新增 `StraightBulletWeaponUpgradeDefinitionSO` 和 `CircleBulletWeaponUpgradeDefinitionSO`，分别保存对应武器的升级值。
- `CardAuthoring.Baker` 会为每张武器卡创建独立的卡牌配置 Entity，并挂载通用 `WeaponCardConfig` 与对应类型的配置组件。
- 第 4-5 步已将 `UpgradeCardPoolEntry` 和 `UpgradeCardOption` 的武器数值字段改为卡牌配置 Entity 引用，详见后续记录。
- Unity 编辑器需要重新导入脚本、确认新 SO 引用并重新烘焙 SubScene；命令行构建仍受缺少 `Temp/obj/Assembly-CSharp/project.assets.json` 阻断。

## 2026-08-16 - 架构改造 - 卡牌数据引用化（第 4-5 步）

- 简化 `UpgradeCardPoolEntry` 和 `UpgradeCardOption`，移除武器基础数值、升级数值和子弹预制体等武器专属字段，只保留通用卡牌信息、`WeaponId`、描述文本和 `CardConfigEntity`。
- `CardAuthoring.Baker` 不再把武器数值展开写入卡牌 Buffer，而是把基础值和升级值写入卡牌配置 Entity 上的类型化组件。
- `WeaponCardEffectRegistry` 改为从 `CardConfigEntity` 读取 `WeaponCardConfig`、`StraightBulletWeaponCardConfig` 或 `CircleBulletWeaponCardConfig`，统一支持首次解锁、已有武器升级和升级描述预览。
- `CardDescriptionReplace` 的基础描述替换改为读取类型化配置组件；描述中不存在的占位符保持原样。
- Unity 编辑器需要重新编译脚本并重新烘焙 SubScene，然后验证属性卡、首次解锁、重复升级、基础描述和升级描述。

## 2026-08-16 - V0 - AreaBulletWeapon 领域武器第一阶段

- 按当前目录结构新增 `Assets/Scripts/Weapon/AreaBulletWeapon.cs`，领域武器在玩家脚下生成一个领域实体，位置抬高 0.1 米，并根据攻击范围同步缩放。
- 新增 `AreaBulletAuthoring` 和 `AreaBulletData`，让 `Assets/Prefabs/BulletPrefab/AreaBullet.prefab` 能被 Baker 识别为领域预制体。
- 新增 `AreaBulletWeaponDefinitionSO` 和 `AreaBulletWeaponUpgradeDefinitionSO`，分别保存攻击伤害、攻击冷却、攻击范围以及对应升级值。
- 接入 `AreaBulletWeaponCardConfig`、`WeaponIds.AreaBulletWeapon` 和 `AreaBulletWeaponCardEffectHandler`，支持领域武器首次解锁、重复升级和基础/升级描述替换。
- `AreaBulletWeaponSystem` 使用 Unity Physics 的 `OverlapSphere`，每次攻击只对范围内每个敌人写入一次 `DamageThisFrame`，不为单个敌人保存独立冷却。
- 当前默认配置为伤害 20、冷却 1 秒、范围 5；升级为伤害 +10、冷却减少 0.1 秒、范围 +0.5，后续可在对应 SO 中调整。
- Unity Play Mode 验收待执行：首次抽取、领域位置、范围缩放、每秒范围伤害、重复升级和死亡/复活后的领域状态。
## 2026-08-16 - V0 - 修复 AreaBulletWeapon 解锁校验

- `AreaBulletWeaponCardEffectHandler` 不再把 `AreaBulletData` 当作解锁领域武器的前置条件。
- 该标记不参与领域实例化、位置同步、缩放或范围伤害；预制体实体有效时即可正常解锁并由 `AreaBulletWeaponSystem` 生成领域。
- 保留预制体实体为空或已失效时的拦截，避免无效配置进入运行时。
## 2026-08-16 - V0 - 修复 AreaBulletWeapon 伤害缓冲区并发访问

- `AreaBulletWeaponSystem` 在写入 `DamageThisFrame` 前调用 `CompleteAllTrackedJobs()`。
- 直线子弹的 `BulletAttackJob` 与领域攻击都可能写入同一敌人的伤害 Buffer；完成已有 Job 后再直接访问，避免 `InvalidOperationException`。
- 当前实现优先保证伤害结算正确；后续性能优化时可将领域范围伤害改为 Job，并接入统一依赖链。
## 2026-08-16 - V0 - 修复 AreaBulletWeapon 结构变化后的 Lookup 失效

- 移除领域系统中在结构变化前创建的 `ComponentLookup` 和 `BufferLookup`。
- 完成已有 Job 后，改用 `EntityManager` 检查敌人组件并读取 `DamageThisFrame`，避免旧 Lookup 触发 SafetyHandle 异常。
- 领域成功写入伤害时增加 Debug.Log，输出敌人实体索引和本次伤害值。
## 2026-08-17 - V0 - EnemyWave 波次生成系统第一阶段

- 在 `Assets/Scripts/EnemyWave/EnemyWaveSystem.cs` 新增 `EnemyWaveData`、`EnemyWaveState` 和 `EnemyWaveAuthoring`。
- 支持第一波敌人数量、每波增加数量、生成间隔、清波等待时间、生成距离和场上敌人上限配置。
- `EnemyWaveSystem` 会在当前波全部生成且场上敌人清空后，等待配置时间再开始下一波。
- 现阶段每波仍使用同一个敌人预制体；后续再接入多敌人类型、权重和 Boss 波次。
- 旧 `EnemySpawnSystem` 检测到 `EnemyWaveData` 后自动停止，避免新旧生成器重复刷怪。
- 已将 `EnemyWaveAuthoring` 挂到 `MoonLevel/EntityScene` 的 `EnemySpawner` 对象上，默认配置为第一波 5 个敌人、每波增加 2 个、生成间隔 1 秒、清波后等待 3 秒。
## 2026-08-17 - V0 - EnemyWave 改为 ScriptableObject 波次配置

- 新增 `Assets/Scripts/EnemyWave/EnemyWaveConfigSO`，一个 SO 文件可配置多个波次。
- 每个波次独立配置敌人预制体、敌人数量、生成间隔、清波等待时间、生成距离和场上敌人上限。
- `EnemyWaveAuthoring.Baker` 将 SO 列表烘焙为 `DynamicBuffer<EnemyWaveDefinition>`，运行时不再使用固定的首波数量递增公式。
- 增加 `RepeatLastWave` 配置；开启时最后一波会持续重复，关闭时所有波次完成后停止生成。
- 已创建并接入 `Assets/SO/EnemyWave/EnemyWaveConfig.asset`，场景中的 `EnemyWaveAuthoring` 改为引用该资产。
## 2026-08-17 - 修复 EnemyWaveSystem 的 Unity 脚本引用错误

- 原因是 `EnemyWaveSystem.cs` 同时包含 ECS System 和 `EnemyWaveAuthoring`，场景引用该文件时 Unity 将其识别为 `EnemyWaveSystem` 组件。
- 拆分为 `EnemyWaveComponents.cs`、`EnemyWaveConfigSO.cs`、`EnemyWaveAuthoring.cs` 和 `EnemyWaveSystem.cs`。
- 场景现在引用 `EnemyWaveAuthoring.cs`，波次 SO 引用 `EnemyWaveConfigSO.cs`，ECS System 不再作为 GameObject 组件挂载。

## 2026-08-17 - V0 - 增加波次持续时间和超时清场

目标：
- 为每个波次增加独立持续时间；时间到，或本波计划敌人全部生成且玩家提前清空场上敌人时结束当前波次。
- 时间到时清理场上敌人，但不让被系统清除的敌人生成经验球。

改动：
- `EnemyWaveDefinition` 和 `EnemyWaveEntry` 新增 `WaveDuration`，`0` 表示不限制持续时间。
- `EnemyWaveState` 新增 `WaveElapsedTime`、`HasSpawnedAnyEnemy` 和 `IsWaveEnded`，区分波次计时、首次生成和结束状态。
- `EnemyWaveAuthoring.Baker` 将每波持续时间烘焙到 ECS Buffer，并初始化新的运行时状态。
- `EnemyWaveSystem` 每帧累计当前波计时；达到持续时间后，通过初始化 ECB 销毁场上仍存活的敌人根实体和 `LinkedEntityGroup` 子实体。
- 超时清理不启用 `CharacterDead`，直接销毁实体，因此不会触发 `ExperienceDropSpawnSystem`；玩家击杀仍沿用原有经验掉落流程。
- 提前结束本波必须同时满足：`RemainingToSpawn <= 0`（本波计划敌人已全部生成）、场上活敌人为 0（玩家已全部击杀），并且 `WaveElapsedTime` 尚未达到 `WaveDuration`；仍有敌人未生成时不会提前切波。
- 当前 `Assets/SO/EnemyWave/EnemyWaveConfig.asset` 的三波持续时间均配置为 40 秒。

验证：
- 已完成静态代码和配置检查。
- 尚未在 Unity Play Mode 验证 40 秒超时清场、被清除敌人不掉经验、玩家提前清场和下一波 `WaveClearDelay`。

剩余风险：
- 超时清理使用 ECB，实体会在初始化 ECB 播放后销毁，因此波次结束到开始计算清场等待之间至少跨一个 ECS 更新时序。
- 当前清理范围是场上所有未标记 `CharacterDead` 的 `EnemyTag` 根实体；未来多房间或多波次并行时需要增加归属标识。

## 2026-08-17 - V0 - 将升级选卡延后到波次结束

目标：
- 升级过程中只记录待选择次数，不在波次进行中打开卡牌面板；当前波次结束后再处理升级选择。

改动：
- `PlayerUpgradeOptionGenerationSystem` 增加 `EnemyWaveState.IsWaveEnded` 检查，波次进行中不生成卡牌选项、不展示面板。
- 波次结束后，原有的多级升级流程仍按轮次生成三选一卡牌，玩家每选完一轮才消费一次 `PendingSelections`。
- `EnemyWaveSystem` 在清波等待阶段检测 `PendingSelections` 和 `PlayerUpgradeChoiceState.IsWaitingForSelection`，待选卡牌未处理完时暂停 `WaveClearDelay`，避免波次切换覆盖选卡过程。

验证：
- 已完成静态代码引用和条件检查。
- 尚未在 Unity Play Mode 验证波次中升级不弹窗、波次结束弹窗、多级升级逐轮选择以及选完后恢复下一波计时。

## 2026-08-17 - V0 - YuanChengEnemy 远程敌人第一阶段

目标：
- 在现有敌人、伤害和波次框架中接入第二种敌人：远程敌人。

改动：
- `YuanChengEnemyAuthoring` 烘焙 `EnemyTag`、远程攻击数据和攻击冷却；预制体可独立配置攻击范围 `a` 与停止靠近距离 `b`。
- 远程敌人在距离玩家大于 `b` 时靠近，在距离小于 `b` 时后退保持最小距离，避免继续贴近玩家；`b` 会在烘焙时限制为不大于 `a`。
- 远程敌人进入攻击范围 `a` 后按冷却生成 `YuanChengEnemyBullet`，子弹朝玩家当前位置发射。
- `YuanChengEnemyBulletAuthoring` 增加子弹运行数据、生命周期和销毁标记；命中玩家后向 `DamageThisFrame` 写入伤害，玩家无敌或已死亡时只销毁子弹不造成伤害。
- 远程子弹预制体改用 `EnemyBullet` 层；近战 `EnemyMoveToPlayerJob` 排除远程敌人，避免两个移动系统同时写入移动方向。
- 当前 `YuanChengEnemy.prefab` 默认配置为攻击范围 10、停止距离 6、伤害 10、冷却 1.5 秒、子弹速度 8、子弹生命周期 8 秒。

验证：
- 已完成脚本、组件引用、预制体字段和物理层静态检查。
- 尚未在 Unity Play Mode 验证远程敌人的停距、攻击触发、子弹命中、子弹生命周期和玩家无敌期间行为。

## 2026-08-17 - 修复远程子弹生成后不移动

- 原因：`YuanChengEnemyBulletMoveSystem` 将 `EnabledRefRW<DestroyEntityFlag>` 放入查询，ECS 默认过滤掉初始禁用销毁标记的子弹。
- 修改：移动系统改为查询所有远程子弹，通过 `ComponentLookup<DestroyEntityFlag>` 跳过已经标记销毁的实体，并在生命周期结束时启用销毁标记。
- 结果：新生成的远程子弹可以进入移动更新，命中和超时销毁仍沿用原有流程。

## 2026-08-17 - 修复远程子弹销毁标记的 Job 依赖冲突

- 原因：`YuanChengEnemyBulletMoveSystem` 读取 `DestroyEntityFlag` 时，物理阶段的 `BulletAttackJob` 仍可能在写入同一组件。
- 修改：移动系统读取销毁状态前调用 `CompleteAllTrackedJobs()`，确保物理攻击 Job 完成后再访问 `ComponentLookup`。
- 结果：消除 `previously scheduled job BulletAttackJob writes to ComponentLookup<DestroyEntityFlag>` 的 SafetyHandle 异常。

## 2026-08-18 - V0 - BossOne 第一阶段混合型 Boss

目标：
- 在不叠加近战和远程小怪完整 Authoring 的前提下，让第一种 Boss 同时具备近战接触攻击和远程环形弹幕。

改动：
- 新增 `Assets/Scripts/Authoring/EnemyAuthoring/BossOneAuthoring.cs`，只负责 Boss 自己的配置烘焙。
- `BossOneAuthoring` 烘焙 `EnemyTag`、`EnemyAttackData` 和 `EnemyCooldownExpirationTimestamp`，近战攻击直接复用 `EnemyAttackSystem`。
- 新增 `BossOneData` 和 `BossOneCooldown`，独立保存弹幕预制体、伤害、冷却、数量、速度和生命周期。
- 新增 `BossOneBarrageSystem`，以玩家方向为环形弹幕的起始方向，周期性生成多个 `YuanChengEnemyBullet`。
- Boss 弹幕复用远程子弹已有的移动、命中、玩家无敌处理和销毁流程，避免复制子弹逻辑。
- `BossOneEnemy.prefab` 移除远程小怪 Authoring 的语义，改为 Boss 专用 Authoring；默认生命 1000、移动速度 1.5、接触伤害 40、8 发弹幕。
- 当时的 Boss 出场方案使用波次 `EnemyPrefab` 字段；该字段已在后续多敌人和 Boss 配置改造中删除，现改由 `BossPrefab` 和 `BossCount` 表达。

验证：
- 已完成脚本引用、组件字段、预制体脚本 GUID 和弹幕预制体引用的静态检查。
- 尚未在 Unity 编辑器中重新烘焙 SubScene，也尚未进行近战、弹幕、死亡和 Boss 波次 Play Mode 验证。

剩余风险：
- Boss 弹幕系统依赖 `YuanChengEnemyBullet` 预制体同时包含 `YuanChengEnemyBulletData` 和 `YuanChengEnemyBulletLifetime`。
- 当前 Boss 是单阶段版本；护盾、召唤、多阶段和特殊技能留到后续版本。

## 2026-08-18 - V0 - UI 轻量 MVVM 基础层与懒加载入口

目标：
- 为后续玩家 HUD、波次 HUD、升级卡牌、Boss 血条、暂停和结算界面建立统一 UI 架构。
- 保证 UI 预制体不需要一开始放在场景中，而是在首次使用时实例化。

设计：
- ECS 继续作为游戏状态和规则的权威 Model，不把 ECS 组件直接暴露给 View。
- `UiViewModelBase` 提供可观察属性和可见状态；ViewModel 不依赖 Unity 或 `EntityManager`。
- `UiViewBase<TViewModel>` 负责绑定和解绑 ViewModel，具体 View 只处理视觉刷新。
- `UpgradeCardViewModel` 和 `UpgradeSelectionViewModel` 先为升级卡牌迁移准备纯 UI 数据和选择命令入口。
- `UiLazyViewLoader` 采用“首次实例化、隐藏缓存、显式释放”的策略；当前使用预制体引用作为加载入口，后续规模扩大时可替换为 Addressables。
- `UIManager` 暂时保留现有升级卡牌面板入口，同时增加运行时 UI 根节点和懒加载 API，避免在面板尚未拼装时破坏现有功能。

改动文件：
- `Assets/Scripts/UI/ViewModel/UiViewModelBase.cs`
- `Assets/Scripts/UI/ViewModel/UpgradeCardViewModel.cs`
- `Assets/Scripts/UI/ViewModel/UpgradeSelectionViewModel.cs`
- `Assets/Scripts/UI/View/UiViewBase.cs`
- `Assets/Scripts/UI/View/UiLazyViewLoader.cs`
- `Assets/Scripts/UI/UiPanelId.cs`
- `Assets/Scripts/UI/UIManager.cs`

验证：
- 已完成静态引用、泛型约束、懒加载缓存和旧入口兼容性检查。
- 尚未在 Unity 中验证 ViewModel 事件刷新和预制体实际实例化；因为当前面板预制体尚未完成。

剩余工作：
- 新增 ECS-to-UI Bridge，将 `PlayerUpgradeChoiceState` 和 `UpgradeCardOption` 转换为 `UpgradeSelectionViewModel`。
- 将 `UpgradeCardPanelView` 和 `UpgradeCardView` 迁移为新 View 基类。

## 2026-08-18 - V0 - UI MVVM 基础代码注释补充

目标：
- 让当前新增的 MVVM 基础文件能够被后续开发直接阅读和维护。

改动：
- 为 `UiViewModelBase` 补充可观察属性、显示状态、属性通知和 Dispose 生命周期说明。
- 为 `UpgradeCardViewModel` 和 `UpgradeSelectionViewModel` 补充 ECS 数据转换、选卡状态和命令事件说明。
- 为 `UiViewBase` 补充绑定、解绑、刷新和事件订阅生命周期说明。
- 为 `UiLazyViewLoader` 补充首次实例化、缓存隐藏、显式释放和未来 Addressables 替换边界说明。
- 为 `UiPanelId` 和 `UIManager` 补充面板标识、运行时根节点、旧入口兼容和懒加载 API 说明。

验证：
- 本次只增加中文注释，没有改变运行逻辑。
- 已完成静态文件检查；Unity 编译和运行验证仍需在编辑器中进行。

## 2026-08-18 - V0 - 增加玩家金币运行时属性

目标：
- 在玩家实体上建立金币属性，为后续金币掉落、拾取、UI 和商店系统提供运行时数据基础。

改动：
- 明确 `ExperienceAndGoldAuthoring.cs` 只属于敌人经验和金币掉落逻辑，不能用于添加玩家属性。
- 在 `ExperienceAndGoldPickupAuthoring.cs` 中新增 `PlayerGold` ECS 组件，使用 `int Value` 保存玩家金币数量。
- 新增 `InitialGold` Inspector 配置，并在 Baker 阶段使用 `math.max(0, InitialGold)` 防止初始金币为负数。
- 在 `Player.prefab` 中显式配置 `InitialGold: 0`。
- 本次只初始化玩家金币属性，不修改经验球逻辑，也不生成金币掉落物。

验证：
- 已完成脚本归属、组件添加位置和预制体字段的静态检查。
- 尚未在 Unity 中重新烘焙并读取玩家实体的 `PlayerGold`，后续金币系统接入时需要补充 Play Mode 验证。

## 2026-08-18 - V0 - 金币拾取基础系统

目标：
- 在已有玩家金币属性之上建立独立的金币拾取逻辑，为后续金币预制体和敌人掉落接入提供运行时入口。

改动：
- 新增 `Assets/Scripts/Authoring/GoldAuthoring/GoldPickupAuthoring.cs`。
- 新增 `GoldOrbValue`，金币预制体通过它保存单个金币的整数价值。
- `GoldPickupAuthoring` Baker 自动添加禁用的 `DestroyEntityFlag`，拾取后由统一销毁系统处理实体生命周期。
- 新增 `GoldPickupSystem`，复用玩家现有 `PlayerExpPickInfo` 的吸附半径、拾取半径和吸附速度。
- 金币进入拾取半径后增加 `PlayerGold.Value`；进入吸附范围但未拾取时向玩家移动；玩家死亡期间不吸附或拾取金币。
- 金币系统与 `ExperiencePickupSystem` 分开，经验球仍只修改 `PlayerExperience`。
- 当前没有修改敌人掉落配置，也没有要求不存在的金币预制体引用。

验证：
- 已完成脚本、组件、系统更新顺序和统一销毁标记的静态检查。
- 尚未在 Unity 中创建金币预制体并进行吸附、拾取和销毁 Play Mode 验证。

## 2026-08-18 - V0 - 金币掉落接入经验掉落链路

目标：
- 让金币完全复用敌人经验球的“敌人配置 -> 死亡生成 -> 玩家吸附拾取 -> 统一销毁”流程，同时保持经验和金币数据独立。

改动：
- 将玩家初始金币配置从 `ExperienceAndGoldPickupAuthoring` 移动到 `PlayerAuthoring.InitialGold`，并由 `PlayerAuthoring.Baker` 初始化 `PlayerGold`。
- `EnemyExperienceDropData` 新增 `GoldCoinPrefab` 和 `GoldValue`，敌人预制体上的 `ExperienceAndGoldAuthoring` 现在可以独立配置金币预制体和金币数量。
- `ExperienceDropSpawnSystem` 在敌人死亡时同时生成经验球和金币；金币与经验球使用略微错开的生成位置，避免完全重叠。
- `GoldCoinBall.prefab` 挂载 `GoldPickupAuthoring`，默认金币实体价值为 1，并包含禁用的 `DestroyEntityFlag`。
- 当前三个敌人预制体已接入金币预制体：普通近战 1 金币、远程敌人 2 金币、Boss 10 金币；这些数值仍可在 Inspector 中调整。
- 金币掉落仍沿用 `ExperienceDropSpawned` 一次性标记，保证同一个敌人不会重复生成经验或金币。

验证：
- 已完成敌人预制体引用、金币预制体 Authoring、运行时组件字段和掉落系统静态检查。
- 尚未在 Unity 中重新烘焙全部 SubScene 并进行敌人死亡同时掉落、金币吸附、金币计数和金币销毁的 Play Mode 验证。

## 2026-08-18 - V0 - 整理玩家金币组件归属

- 将 `PlayerGold` 组件定义从 `ExperienceAndGoldPickupAuthoring.cs` 移动到 `PlayerAuthoring.cs`。
- 现在玩家 Authoring 同时负责金币组件定义、初始金币配置和 Baker 初始化；经验 Authoring 只负责经验、等级和升级流程。
- 运行时行为不变，避免经验模块继续承担货币组件的归属职责。

## 2026-08-18 - V0 - 重命名经验与金币 Authoring 文件

目标：
- 让文件名准确反映当前脚本同时负责经验和金币相关逻辑的职责。

改动：
- `ExperienceAuthoring.cs` 重命名为 `ExperienceAndGoldAuthoring.cs`，类名和 Baker 泛型同步更新。
- `ExperiencePickupAuthoring.cs` 重命名为 `ExperienceAndGoldPickupAuthoring.cs`，类名和 Baker 泛型同步更新。
- `BossOneAuthoring` 的 `RequireComponent` 引用同步更新为 `ExperienceAndGoldAuthoring`。
- 两个原有 `.meta` 文件的 GUID 保持不变，因此玩家、普通敌人、远程敌人和 Boss 预制体上的脚本引用无需重绑。
- 文档中的当前文件名和职责说明同步更新。

## 2026-08-18 - V0 - 修复金币 Baker 重复销毁组件烘焙错误

问题：
- Unity Entities 增量烘焙报错：`GoldPickupAuthoring+Baker` 尝试向 Player 实体重复添加 `DestroyEntityFlag`，而该组件已经由 `CharacterAuthoring+Baker` 添加。
- 即使当前 Player 和金币预制体的序列化配置没有直接重复挂载，旧的增量烘焙状态也可能把这一冲突暴露出来。

改动：
- `GoldPickupAuthoring.Baker` 不再添加 `DestroyEntityFlag`，只烘焙金币价值组件 `GoldOrbValue`。
- `GoldPickupAuthoring.Baker` 增加误挂检查：如果同一 GameObject 带有 `CharacterAuthoring`，跳过金币数据烘焙并输出错误提示，避免 Player/Enemy 被错误识别为金币实体。
- `GoldPickupSystem` 保留已有兜底：金币存在 `DestroyEntityFlag` 时使用统一销毁流程，否则直接通过 ECB 销毁金币实体。
- 这样金币拾取物不再与角色 Baker 竞争同一个销毁组件，避免 Player/金币实体的重复组件烘焙异常。

验证：
- 已静态确认 `GoldCoinBall.prefab` 仅挂载 `GoldPickupAuthoring`，Player 场景对象未序列化挂载 `GoldPickupAuthoring`。
- 需要在 Unity 中重新导入脚本并重新烘焙 `Assets/Scenes/MoonLevel/EntityScene.unity`，确认增量烘焙错误消失，再验证金币拾取后的直接销毁。

## 2026-08-18 - V0 - 金币掉落链路与经验球统一

目标：
- 让金币球完全遵循经验球的生成方式：掉落价值只由敌人预制体配置，金币预制体不保存业务数据。

改动：
- 删除 `GoldPickupAuthoring.cs`，并从 `GoldCoinBall.prefab` 移除该组件；金币预制体现在只保留模型和碰撞外观配置。
- 将 `GoldOrbValue` 放入 `ExperienceAndGoldAuthoring.cs`，与 `ExperienceOrbValue` 同属掉落运行时数据。
- `ExperienceDropSpawnSystem` 在实例化金币后动态添加 `GoldOrbValue`、`DestroyEntityFlag`，并禁用销毁标记；流程与经验球一致。
- 将 `GoldPickupSystem` 移入 `ExperienceAndGoldPickupAuthoring.cs`，复用玩家拾取范围、吸附速度和统一销毁流程，只增加 `PlayerGold`。
- `GoldPickupSystem` 对销毁标记保留存在性保护；正常掉落走统一销毁标记，调试场景手动创建的金币则使用 ECB 直接销毁。
- 金币数量继续完全由敌人预制体 `ExperienceAndGoldAuthoring.GoldValue` 配置，`GoldCoinBall` 不再拥有独立的 `GoldValue` Inspector 字段。

验证：
- 已完成静态引用检查：工程中不再存在 `GoldPickupAuthoring` 的代码或预制体引用。
- 需要在 Unity 中重新导入脚本并重新烘焙 SubScene，验证普通敌人、远程敌人和 Boss 的金币数量分别按其 Inspector 配置生成。

## 2026-08-19 - V0 - 接入 BossStatusView

目标：
- 在 GameHud 中显示当前存活 Boss 的名称和生命值。
- 没有 Boss 或 Boss 死亡后隐藏 Boss 状态栏。

改动：
- 新增 `BossStatusViewModel`，保存 Boss 名称、当前生命、最大生命和血量比例。
- 新增 `BossStatusView`，绑定场景中的 `BossNameText`、`BossHealthBar` 和 `BossHealthBarValue`。
- 新增 `BossStatusBridge`，查询带有 `BossOneData` 且未启用 `CharacterDead` 的 Boss 实体，并读取 `BossOneData.BossName`、`CharacterCurrentHp` 和 `CharacterMaxHp`。
- 将 View 和 Bridge 挂载到 `GameScene` 的 `GameHudView/BossStatusView` 根节点。
- 隐藏时只关闭名称和血条子对象，保留根节点和 Bridge 激活，以便后续 Boss 出现时能够继续检测。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 已通过，0 个警告，0 个错误。
- 尚未在 Unity Play Mode 验证 Boss 出现、受伤、死亡后隐藏，以及下一只 Boss 出现时重新显示。

## 2026-08-19 - V0 - 重做 OverlayLayer 属性升级面板

目标：
- 将原来的通用三选一卡牌面板替换为波次结束时使用的属性升级面板。
- 只有玩家在本波次确实升级过，且存在待处理升级次数时才打开面板。
- 属性升级每轮四选一，刷新按钮消耗金币并使下一次刷新费用翻倍。

改动：
- 新增 `UpgradeCardPoolType`，将卡牌池明确分为 `Attribute` 属性牌堆和 `Shop` 武器道具牌堆；本轮 `UpgradeAttrPanel` 只读取属性牌堆。
- 新增 `PlayerUpgradeRefreshState` ECS 组件，保存当前刷新费用、已刷新次数和所属波次，默认费用为 1 金币。
- 新增 `UpgradeCardOptionUtility`，统一执行属性牌筛选和四张无放回抽取，首次展示与刷新使用同一规则。
- `PlayerUpgradeOptionGenerationSystem` 改为在波次结束时从属性牌堆生成最多四张属性牌；没有 `PendingSelections` 时不打开面板。
- `PlayerUpgradeSelectionSystem` 选择一张属性牌后只扣除一次待选升级；本波还有升级次数时保留面板，下一帧生成下一轮四张牌，全部完成后才隐藏。
- 新增 `UpgradeAttrPanelViewModel`、`UpgradeAttrPanelView`、`UpgradeAttrPanelBridge` 和 `UpgradeAttrCardView`，复用现有 `OverlayLayer/UpgradeAttrPanel`、`CardContainer`、`ButtonRefresh`、`CardName`、`CardEffectText` 节点。
- 刷新按钮会从 `PlayerGold` 扣除当前费用，费用按 1、2、4、8……翻倍，并更新 `刷新-{cost}` 文本；金币不足时按钮不可用。
- `UpgradeAttrCardView.prefab` 已绑定新的单卡 View；属性卡牌资源新增“增加拾取速度（一级）”，保证当前属性牌堆可以稳定四选一。
- `UIManager` 新增属性升级面板入口，旧通用面板入口保留但不再由当前升级系统调用。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 已通过，0 个警告，0 个错误。
- 尚未在 Unity Play Mode 验证升级发生/未发生时的面板显示、四选一、刷新扣金翻倍、连续多级升级和波次继续流程。

## 2026-08-19 - V0 - 修复属性升级刷新费用文本不更新

问题：
- 刷新按钮的金币扣除和费用翻倍逻辑正常，但按钮文本始终显示第一次费用。
- `UpgradeAttrPanelBridge` 与 `UpgradeAttrPanelView` 的 `Awake` 执行顺序不固定；Bridge 可能先绑定 ViewModel，使 View 在 `Awake` 中读取到已经渲染过的“刷新-1”，并错误地将其保存为固定模板。

改动：
- `UpgradeAttrPanelView` 只有在场景文本仍包含 `{cost}` 占位符时才读取并保存自定义模板。
- 如果读取到的是已替换费用的文本，则继续使用默认 `刷新-{cost}` 模板，确保后续刷新可以显示 `刷新-2`、`刷新-4`、`刷新-8` 等最新费用。

验证：
- 已通过代码静态检查，需在 Unity Play Mode 点击刷新按钮确认文本随费用翻倍同步变化。

## 2026-08-19 - V0 - 接入 UpgradeShopPanel 商店基础闭环

目标：
- 在每波结束后打开商店；本波有升级时先完成属性选卡，再进入商店。
- 商店展示武器/道具卡，支持价格、图标、刷新、锁定、购买、背包栏位和玩家属性同步。

改动：
- `UpgradeCardDefinition` 增加 `Icon` 卡牌图标和 `Price` 商店售价字段；价格会烘焙到 `UpgradeCardPoolEntry`，图标和价格保存在 `CardPresentationConfig`。
- 属性卡的 `UpgradeAttrPanel` 也读取 Icon；属性卡选择后，右侧 `PlayerAttrView` 通过共享 Bridge 实时显示移速、拾取范围、拾取速度和最大生命。
- 新增 `PlayerShopState`、`PlayerShopRefreshState`、`ShopCardOption`、`PlayerShopCommand` 和 `PlayerOwnedCard`，把商店状态、刷新费用、命令和已购栏位从 UI 中分离出来。
- 新增 `PlayerShopSystem`：从 `Shop` 牌堆抽牌；刷新只替换未锁定牌；锁定牌跨刷新和下一波保留；购买前检查金币与武器 6 格/道具 10 格限制。
- 武器购买复用 `WeaponCardEffectRegistry` 的首次解锁和已有武器升级逻辑；道具购买复用属性卡的 `AttributeType` 与 `AttributeValue` 加成逻辑。
- 新增 `UpgradeShopPanelViewModel`、`UpgradeShopPanelView`、`UpgradeShopCardView`、`UpgradeShopPanelBridge` 和 `PlayerAttributePanelView/Bridge`。
- 商店使用既有 `UpgradeWeaponCardView`、`UpgradeItemCardView`、`SingleSlot` 预制体；`CardDescriptionText` 显示卡牌描述，`CardEffectText` 根据武器首次获得/升级状态显示对应内容，`BtnBuy` 显示 `{cost}` 替换后的价格。
- `ButtonGoNext` 成为进入下一波的明确确认按钮；波次结束后不会再自动通过 `WaveClearDelay` 切波，必须完成属性升级并点击商店的“进入下一波”。
- `UIManager` 会查找现有 `UpgradeShopPanel` 和两个 `PlayerAttrView` 节点，运行时自动补齐 Bridge，减少手工修改场景层级的成本。

验证：
- 使用临时加入新脚本的 Unity 工程编译项执行 `dotnet build ECSSurivours.sln --no-restore`，0 个警告、0 个错误；临时工程文件改动已移除。
- 尚未在 Unity Play Mode 验证商店卡牌实例化、Icon 显示、刷新锁定、购买效果、栏位数量和 ButtonGoNext 切波。

## 2026-08-19 - V0 - 道具卡支持多属性效果

目标：
- 允许一张道具卡同时修改多个玩家属性，例如移动速度 +4、最大生命 -1。

改动：
- `UpgradeCardDefinition` 新增 `ItemEffects` 列表，每条配置包含属性类型和属性值；正数表示增加，负数表示减少。
- 新增 `ItemAttributeEffect` ECS Buffer，挂在每张道具卡的 `CardConfigEntity` 上，保存该道具的全部属性效果。
- `CardAuthoring.Baker` 在烘焙道具卡时写入效果列表；如果旧道具未配置 `ItemEffects`，自动回退使用旧版 `AttributeType/AttributeValue`，保证旧资源兼容。
- `CardEffect` 将道具购买处理改为遍历全部 `ItemAttributeEffect`，逐条应用移动速度、拾取范围、拾取速度和最大生命修改。
- 属性卡仍保持单属性配置，武器卡处理路径不变。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 通过，0 个警告，0 个错误。
- 尚未在 Unity Inspector 配置实际多属性道具并通过 Play Mode 验证属性变化和 UI 同步。

## 2026-08-19 - V0 - 修复商店卡牌预制体实例化异常

问题：
- 打开商店时，`UpgradeShopPanelView.RenderCards` 在实例化卡牌预制体处抛出 `InvalidCastException`，导致卡牌无法创建。

原因：
- `UIManager` 在商店面板激活前调用 `UpgradeShopPanelBridge.Configure` 时，Bridge 还没有缓存同一面板上的 View，导致 View 没有拿到 UIManager 中配置的正确预制体引用，只使用了旧的序列化数据。

改动：
- `UpgradeShopPanelView` 和 `UpgradeShopPanelBridge` 明确使用 `GameObject` 保存卡牌/槽位预制体引用。
- `UpgradeShopPanelBridge.Configure` 在组件 `Awake` 之前被调用时，也会主动通过 `GetComponent<UpgradeShopPanelView>()` 缓存 View，再把预制体引用传给 View。
- 卡牌和玩家武器/道具槽位继续使用明确的 GameObject 预制体进行泛型实例化。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 通过，0 个警告，0 个错误。
- 尚未在 Unity Play Mode 重新打开商店验证实际卡牌显示。

补充修复：
- 保留 Inspector 中的 `GameObject` 预制体字段，但渲染时改用 `UnityEngine.Object.Instantiate` 非泛型重载，避开 Unity 对旧序列化引用执行 `Instantiate<GameObject>` 时的无效类型转换。
- 实例化结果增加 `GameObject`/`Component` 类型检查，并在异常引用时输出原对象和实例的实际类型。

最终修复：
- 当前 Unity 版本的非泛型 `Object.Instantiate(Object, ...)` 返回基础 `UnityEngine.Object` 包装，无法稳定转换回 `GameObject`。
- 商店卡牌和槽位现在实例化预制体根 `Transform`，再通过 `instanceTransform.gameObject` 取得实例根对象，避免 GameObject 泛型转换和 Object 包装转换问题。

## 2026-08-20 - V0 - 收拢商店卡牌预制体资源引用

目标：
- 避免 `UIManager`、`UpgradeShopPanelBridge` 和 `UpgradeShopPanelView` 重复保存同一组卡牌预制体引用。

改动：
- `UIManager` 作为当前阶段的商店 UI 资源所有者，唯一保存 `UpgradeWeaponCardView`、`UpgradeItemCardView` 和 `SingleSlot` 三个预制体引用。
- `UpgradeShopPanelBridge` 删除卡牌/槽位预制体的序列化字段，只负责将 UIManager 传入的引用转发给 View。
- `UpgradeShopPanelView` 删除卡牌/槽位预制体的序列化字段，改为只通过 `Configure` 接收运行时引用。
- `GameScene` 删除 `UpgradeShopPanelView` 和 `UpgradeShopPanelBridge` 上的重复预制体字段，并明确绑定 `UIManager.upgradeShopPanelBridge`。

验证：
- `dotnet build ECSSurivours.sln` 通过，0 个警告，0 个错误。
- 当前场景中卡牌预制体引用只保留在 UIManager 上。

## 2026-08-20 - V0 - 修复道具卡描述字段映射

问题：
- 商店中的道具卡 `CardDescriptionText` 和 `CardEffectText` 显示相同内容。

原因：
- `UpgradeShopPanelBridge` 对道具卡同时使用 `CardDescriptionReplace.GetItemDescription` 填充普通描述和效果描述。

改动：
- `CardDescriptionText` 统一读取卡牌通用 `Description`。
- 道具卡 `CardEffectText` 继续读取专用 `ItemDescription`，未填写时回退到通用描述。
- 武器卡原有的普通描述和首次获得/升级效果描述逻辑不变。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 通过，0 个警告，0 个错误。

## 2026-08-20 - V0 - 接入玩家死亡面板

目标：
- 玩家死亡时显示场景中的 `DeathPanel`，玩家复活后自动关闭。

改动：
- 新增 `PlayerDeathPanelBridge`，常驻在 `UIManager` 上，读取玩家实体的可启用组件 `CharacterDead`。
- `CharacterDead` 启用时显示 `DeathPanel`，复活系统禁用 `CharacterDead` 后隐藏面板。
- `UIManager` 启动时自动查找场景中的 `DeathPanel`，并创建/配置死亡面板 Bridge；面板本身仍保持初始隐藏。
- 使用 ECS 单例玩家查询，并在 UI Bridge 销毁时安全释放查询句柄。

验证：
- 已通过 `dotnet build ECSSurivours.sln --no-restore`，0 个警告，0 个错误。
- 尚未在 Unity Play Mode 验证死亡等待复活期间显示、复活瞬间隐藏，以及重复死亡/复活循环。

## 2026-08-20 - V0 - 修复商店购买时 DynamicBuffer 结构变化异常

问题：
- 首次购买武器时，`CardEffect` 可能给玩家实体添加武器或支持组件，导致 ECS 结构变化。
- 结构变化会使购买前取得的 `DynamicBuffer<ShopCardOption>` 句柄失效，随后移除商店卡牌时触发 `ObjectDisposedException`。

改动：
- `PlayerShopSystem.PurchaseCard` 在应用卡牌效果前先从商店缓冲区移除已购买卡牌，只保留卡牌值副本。
- 卡牌效果和已拥有卡牌记录完成后重新获取 `ShopCardOption` 缓冲区，再补充新的商店卡牌。
- 购买流程不再在结构变化后读取旧的 DynamicBuffer 句柄。

验证：
- 已完成代码级检查，待在 Unity Play Mode 验证首次购买武器、武器升级和道具购买。
## 2026-08-20 - V0 - UIManager 统一面板和资源缓存

目标：
- 移除 UIManager 对卡牌和槽位预制体的 Inspector 依赖。
- 将面板显示/隐藏收敛为按 `UiPanelId` 调用的统一入口。

改动：
- `UIManager` 新增面板实例缓存 `panelCache`，面板首次显示时从 YooAsset `UIPrefab` 包加载并实例化，隐藏时只禁用对象，后续显示复用缓存。
- `UIManager` 新增 UI 子资源缓存 `assetCache`，按地址缓存 `UpgradeAttrCardView`、`UpgradeWeaponCardView`、`UpgradeItemCardView` 和 `SingleSlot` 预制体。
- 新增统一 API：`ShowPanel(UiPanelId)`、`HidePanel(UiPanelId)`、`GetPanelAsync(UiPanelId)` 和 `GetAssetAsync<T>(string)`。
- `UpgradeAttrPanelBridge` 和 `UpgradeShopPanelBridge` 接收 UIManager 从 YooAsset 加载的运行时预制体，不再从 UIManager Inspector 读取资源。
- 属性卡 View 改为通过预制体根 `Transform` 实例化，和商店卡牌保持一致，避免旧版 Unity 的 GameObject 泛型转换问题。
- ECS 升级系统和商店系统改用 `UIManager.ShowPanel/HidePanel`，删除面板专用显示/隐藏调用依赖。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 通过，0 个警告、0 个错误。
- 用户已完成 V0 核心流程 1-6 的 Unity Play Mode 回归测试；重新开始入口暂缓。
- 波次结束后的重新开始入口暂不实现，待单机结算流程单独设计后接入。

补充：
- 为 `UIManager.cs` 的单例初始化、面板缓存、资源缓存、统一显示/隐藏入口、异步加载、Bridge 配置、场景切换和销毁流程补充中文注释，便于后续维护和学习。
## 2026-08-20 - V0 - 对局结束与重新开始

目标：
- 最后一波不循环时结束对局，不再进入商店。
- 增加玩家最大复活次数，次数耗尽后显示重新开始面板。

改动：
- `EnemyWaveState` 增加 `IsVictory`；最后一波完成且 `RepeatLastWave=false` 时设置为胜利并停止波次系统。
- `PlayerAuthoring` 增加 `MaxRespawnCount`，烘焙到 `PlayerRespawnState.RemainingRespawns`。
- 新增可启用组件 `PlayerGameOver`；剩余复活次数为 0 的玩家死亡后启用该组件，停止复活和波次推进。
- 新增 `RestartPanelBridge`，监听胜利/失败状态，懒加载 `RestartPanel` 并绑定 `BtnRestart`。
- `UIManager` 增加 `UiPanelId.Restart`、`RestartPanel` 地址和 `RestartGameAsync`，重新通过 YooAsset 加载 `GameScene`。
- 复活次数耗尽时隐藏普通 `DeathPanel`，避免与 `RestartPanel` 重叠。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 通过，0 个警告、0 个错误。
- 尚未在 Unity Play Mode 验证胜利、失败和重新开始按钮。

## 2026-08-20 - V0 - 动态生成玩家 ECS 实体

目标：
- 不再依赖 GameScene SubScene 中已经烘焙好的场景玩家实体。
- 进入游戏后由 ECS 运行时实例化玩家，为后续本地玩家和远程玩家生成统一入口。

改动：
- 新增 `PlayerSpawnAuthoring`，在 SubScene 中保存 `Player.prefab` 的 `EntityPrefabReference` 和出生位置。
- 新增 `PlayerSpawnSystem`，先提交 `RequestEntityPrefabLoaded`，待 `PrefabLoadResult` 就绪后用 ECB 实例化唯一本地玩家。
- 新增 `LocalPlayerTag`、`RemotePlayerTag`；当前只使用 `LocalPlayerTag`，保留联机身份扩展点。
- 禁用 `EntityScene.unity` 中旧的场景玩家对象，避免出现多个 `PlayerTag` 破坏单例查询。

技术边界：
- YooAsset 加载普通 `GameObject` 不会执行 ECS Baker，因此不能直接用 `Instantiate(GameObject)` 生成可运行的 DOTS 玩家。
- 当前采用 Entities 1.3 的 `EntityPrefabReference`/`PrefabLoadResult` 管线，确保玩家预制体的 ECS、物理、武器和 UI 所需组件完整保留。

验证：
- 已完成代码和场景配置修改。
- 待在 Unity 中重新烘焙 `EntityScene` 并 Play Mode 验证动态玩家生成、相机绑定、输入、HUD、波次和复活流程。

## 2026-08-20 - V0 - 修复商店首次打开无卡牌

问题：
- 波次结束首次打开商店时，面板没有卡牌；点击刷新后才出现。

原因：
- 商店面板从 YooAsset 首次创建时，Bridge 可能在武器卡、道具卡和栏位预制体注入前执行刷新。
- View 会记录当前卡牌的渲染签名，但此时预制体为空，实际没有创建卡牌；卡牌数据随后不变时不会再触发重建。

改动：
- `UpgradeShopPanelView.Configure` 在资源注入完成后清空卡牌和栏位渲染签名，并立即按当前 ViewModel 重绘。
- `PlayerShopSystem` 仅在 `PrepareShopForWave` 已向 `ShopCardOption` Buffer 补入至少一张牌后才请求打开商店。

验证：
- 待在 Unity Play Mode 验证每波首次打开即显示卡牌、刷新、购买补牌和锁定跨波保留。

## 2026-08-20 - V0 - 修复重开后动态玩家遗留与相机空引用

问题：
- 对局结束后点击 RestartPanel 的重新开始，下一局大量报 `MoveCameraSystem` 空引用。

原因：
- 动态实例化的玩家不属于 GameScene 的 SubScene 实体集，卸载场景时不会自动销毁。
- 旧玩家保留了已经随旧 GameScene 销毁的 `CameraTarget` Transform 引用；下一局相机系统继续访问该引用。

改动：
- `UIManager.RestartGameAsync` 加载新场景前调用 `PlayerSpawnSystem.DestroyRuntimePlayers`，销毁本局本地玩家和其 `LinkedEntityGroup`。
- `CameraTargetSingleton.OnDestroy` 清除静态 Instance，确保下一局使用新的场景目标。
- `MoveCameraSystem` 在写入位置前检查 `UnityObjectRef<Transform>` 是否有效，安全跳过场景切换帧。

验证：
- `dotnet build ECSSurivours.sln --no-restore` 通过，0 个警告、0 个错误。
- 待在 Unity Play Mode 连续执行“结束 → 重开”至少两次，验证相机、玩家数量、HUD 和波次均正常。

## 2026-08-20 - V0 - 进入下一波时按最新上限回满生命

目标：
- 玩家真正进入下一波时恢复满血，并正确采纳本波属性选卡和商店道具产生的最大生命变化。

改动：
- 在 `EnemyWaveSystem` 完成下一波索引切换后，读取玩家当前 `CharacterMaxHp` 并写入 `CharacterCurrentHp`。
- 恢复逻辑位于属性选卡完成、商店购买完成、玩家点击 `ButtonGoNext` 放行之后，不缓存上一波或初始生命上限。
- 不修改复活次数、无敌状态、金币或其他局内成长数据。

验证：
- 待在 Unity Play Mode 验证最大生命属性卡、增减最大生命道具后的下一波满血值。

## 2026-08-20 - V0 - 增加波次刷怪数量调试日志

目标：
- 为 B 组敌人压力测试提供可观察的累计生成数量。

改动：
- 在 `EnemyWaveSystem` 的实际敌人实例化提交点记录普通敌人、Boss 和总生成数量。
- 日志使用“已提交生成”表述，说明数量来自 ECB 命令提交，避免与命令回放时机混淆。

验证：
- 待在 Unity Play Mode 运行 B 测试，观察 `[EnemySpawnDebug]` 日志。

## 2026-08-21 - 协作规则 - 网络开发采用教学型模式

背景：
- 项目作者目前没有网络游戏开发经验，后续需要在实现 Fantasy 联机功能的同时建立对客户端、服务器、协议、Session、房间、权威同步和预测的完整理解。

确认的协作方式：
- 后续网络任务默认以零基础学习者为前提，不假设作者已经理解网络游戏术语、Fantasy 生命周期或同步模型。
- 每次先解释功能目标、参与角色、数据流、时序和架构边界，再修改代码。
- 选择 Fantasy API 或消息接口时，说明选择原因、替代方案和当前阶段的取舍。
- 实现后解释新增文件、类型、字段、方法、Handler、Session 和 ECS Bridge 的职责。
- 每次提供启动步骤、验证方法、日志观察方式、常见错误和排查路径。
- 采用“概念 -> 最小例子 -> 项目代码 -> 运行验证 -> 复盘”的节奏，先完成连接和请求响应等小切片，再逐步扩展到房间、玩家同步和服务端权威战斗。

工程约束：
- 协议先修改 `.proto`，再使用 Fantasy 导出工具生成代码；不手工修改生成文件。
- Session、序列化对象和网络线程状态不直接放入 Burst ECS 高频 Job。
- 网络层通过主线程 Adapter、事件或 ECS Bridge 与现有 Unity ECS 连接。

状态：
- 已写入 `Doc/Project_Blueprint.md` 和 `Doc/Development_Status.md`，后续 V1/V2 网络开发默认遵循。
#region-test

## 2026-08-21 - V1准备 - Fantasy协议导出与最小RPC处理器

本次只完成联机基础链路的第1-3步，暂不接入Unity场景连接、Unity ECS或玩法逻辑。

完成内容：
- 修正 `ECSSurvioursServer/Tools/ProtocolExportTool/ExporterSettings.json`，将协议源目录、服务端生成目录和Unity客户端生成目录改为本工作区的Windows路径。
- 运行 `Fantasy.ProtocolExportTool.dll export --silent`，成功生成服务端和客户端两份协议代码。
- 生成内容包含 `C2G_TestRequest`、`G2C_TestResponse`、opcode和 `NetworkProtocolHelper`。客户端现在可以通过生成的 `Session.C2G_TestRequest(string tag)` 发起请求。
- 新增 `ECSSurvioursServer/Server/Hotfix/C2G_TestRequestHandler.cs`。Handler接收请求，将 `request.Tag` 转换为 `Server received: ...`，由Fantasy框架自动发送响应。

教学要点：
- `.proto` 是客户端和服务端共同遵守的通信契约；生成代码的意义是让两端使用同一组字段编号、类型和opcode，避免手写序列化造成不一致。
- 请求/响应协议是一次RPC：客户端发出 `C2G_TestRequest`，服务端处理后返回 `G2C_TestResponse`。Handler是服务端业务入口，负责验证和处理请求，不负责自己解析网络字节流。
- 生成代码不能手工修改；协议有变化时应修改 `.proto` 后重新导出。

验证：
- 协议导出成功；服务端和Unity客户端生成文件均存在，命名空间和调用签名已检查。
- `dotnet build Server.sln --no-restore` 已尝试，但当前机器无法访问 `https://api.nuget.org/v3/index.json`，离线源也没有 `Fantasy-Net`、`NLog` 和需要的 .NET reference packages，因此构建暂不能完成。这个阻塞属于依赖恢复环境，尚未发现编译器层面的代码错误。

下一步：
- 先恢复服务端NuGet依赖并成功编译启动服务端；然后再在Unity测试场景添加Fantasy运行时、连接服务端并调用这个最小RPC。ECS接入放在连接和请求响应验证之后。
