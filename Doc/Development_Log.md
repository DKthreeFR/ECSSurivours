# ECS SurvivorsLike 开发日志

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

修改：在 `ExperiencePickupAuthoring.cs` 中增加 `PlayerLevelState` 和 `PlayerLevelUpEvent`；经验拾取系统只负责累计 `PlayerExperience`，新增 `PlayerLevelSystem` 根据经验阈值提升等级并发出升级事件。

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

改动：新增 `ExperienceAuthoring.cs`、敌人经验球配置和 `ExperienceDropSpawnSystem`。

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
