# ECS SurvivorsLike 开发日志

## 2026-08-28 - 大厅、房间与离房链路瘦身

本次只整理“大厅 -> 创建/加入房间 -> 准备/开始 -> 角色选择/游戏 -> 离开返回”的客户端和服务端代码，不改变协议、错误码或业务规则。

客户端：

- `FantasyNetworkManager` 增加统一的当前 Session 有效性入口，创建、加入、查询、准备、开始和离房请求不再重复书写相同判断。
- `RoomPanel` 将服务端广播和面板重新启用时的房间头部刷新合并为一套逻辑；开始按钮和离房按钮改为精确监听/解绑，避免 `RemoveAllListeners` 误删其他监听。
- `LobbyPanel`、`CreateRoomPanel` 的异步按钮改为命名回调，生命周期解绑与绑定完全对应。

服务端：

- 创建房间与加入房间统一复用房间成员初始化方法，确保对象池复用时身份、准备、生命、位置和输入状态一致。
- 房间广播直接使用权威 `room.State`，删除只返回同一字段的无效包装方法。
- 保留 Fantasy Handler 所需的 `async FTask` 和 `await FTask.CompletedTask`。该类型由框架生成器要求，不能简单改成直接返回 `FTaskCompleted`。

验证：

- 客户端 `Assembly-CSharp.csproj` 编译通过，0 警告、0 错误。
- 服务端 `Server/Hotfix/Hotfix.csproj` 编译通过，0 警告、0 错误。
- 未启动或停止服务端；仍需 Unity 双客户端回归创建、加入、准备、开始、离房和再次入房流程。

## 2026-08-26 - 敌人攻击与玩家死亡复活同步瘦身

本次只整理已经验收过的网络模块，不改变协议或运行规则。

客户端整理：

- 删除重复的 `NetworkRemotePlayerHealthVisualSystem`，将本地/远端 HP、死亡标记、停止攻击、碰撞恢复和视觉隐藏统一到 `NetworkPlayerHealthSyncSystem`。
- 生命同步查询只依赖 `NetworkRoomPlayer`，生命组件改为运行时按存在性更新，保留不同角色预制体的兼容性。
- 将死亡停止、复活恢复、渲染递归分别收敛为 `StopPlayer`、`RestorePlayer`、`SetVisuals`，并用一个 `NativeHashSet<Entity>` 去重 `LinkedEntityGroup + Child` 两套层级关系。
- 生命诊断日志只记录本地玩家 HP/死亡状态变化，删除多名玩家共用同一组日志字段造成的重复刷屏。
- 保留客户端必要的表现边界：死亡清输入/速度、复活恢复碰撞和消融、实体不销毁、UI 继续读取 ECS HP。

服务端整理：

- 新增 `EnemyTargeting` 作为 Enemy 模块唯一的“最近存活玩家”查询入口。
- `EnemyAttackSimulation` 和 `EnemySimulationRunner` 不再各自复制一套最近目标算法，移动与攻击天然共享死亡过滤规则。
- 保留服务端权威的伤害计算、死亡状态、复活 Tick、目标选择和快照广播；客户端没有获得修改权威状态的能力。

结果：

- 删除一个重复客户端系统，减少两套生命同步逻辑交错。
- 删除服务端两份重复目标选择算法，统一移动/攻击目标规则。
- `Assembly-CSharp.csproj` 和服务端 `Hotfix.csproj` 均构建通过，0 警告、0 错误。
- 未启动或停止服务端；待 Unity 回归近战、远程、Boss 攻击，死亡隐藏，3 秒复活和复活后恢复攻击/碰撞。

## 2026-08-26 - 修复远端死亡表现和敌人追踪死亡玩家

问题：A 客户端本地玩家死亡后模型和 DeathPanel 正常，但 B 客户端看到的 A 仍然存在；同时服务端敌人仍会追踪 A 的死亡位置，而不是改追 B。

原因：

- 服务端 `EnemyAttackSimulation` 已经跳过死亡玩家，但 `EnemySimulationRunner.MoveEnemies` 使用的目标选择函数仍遍历全部 `Room.Members`，所以移动追踪和攻击目标规则不一致。
- 敌人与玩家的重叠分离也把死亡玩家当作占位点，死亡位置仍会影响敌人移动。
- 远端玩家实体生成和网络快照到达存在时序差，普通生命同步系统不应假设远端实体一定已经在同一帧完成实例化。

实现：

- `EnemySimulationRunner.TryFindNearestLivingPlayer` 只返回 `IsDead == false` 的成员；如果没有存活玩家，敌人本 Tick 不移动。
- `ResolveOverlaps` 跳过死亡玩家，死亡实体不再阻挡或吸引敌人。
- 远端生命视觉职责最终合并进 `NetworkPlayerHealthSyncSystem`，按 `RoomPlayerId` 应用远端 `CurrentHp/IsDead`，并通过 `DisableRendering` 同时处理远端根实体和 `LinkedEntityGroup/Child` 子实体。
- 远端死亡只隐藏渲染，不销毁实体；服务端复活快照到达后恢复渲染，保持网络身份、位置插值和复活流程完整。

验证：

- `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。
- 服务端 `Hotfix.csproj` 构建通过，0 警告、0 错误。
- 未启动或停止服务端。
- 待双客户端验证 A 死亡、B 视角隐藏、敌人换目标和 A 复活四个阶段。

验收结果：用户确认逻辑正常。A 死亡后 B 视角能隐藏 A，敌人改追存活玩家，A 复活后远端视觉恢复。

## 2026-08-26 - 远端死亡视觉二次修复

用户确认敌人已经能在 A 死亡后改追 B，但 B 客户端仍看得到死亡的 A。

进一步原因与处理：

- 远端视觉系统原先在查询阶段同时要求 `CharacterCurrentHp`、`CharacterMaxHp`、`CharacterDead` 三个组件。不同角色预制体只要缺少一个组件，实体就会被整个查询过滤，导致死亡快照没有机会处理。
- 现在查询只依赖稳定的 `RemotePlayerTag` 和 `NetworkRoomPlayer`，进入循环后再逐项判断并更新可用生命组件。
- 远端模型的根实体和 `LinkedEntityGroup` 子实体统一添加/移除 `DisableRendering`；没有 LinkedEntityGroup 的角色则递归处理 `Child` 层级。
- 两种层级遍历互斥，避免同一帧对同一个实体重复 Add/Remove 组件造成结构变化错误。

验证：

- `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。
- 服务端 `Hotfix.csproj` 构建通过，0 警告、0 错误。
- 未启动或停止服务端。
- 双客户端测试通过：远端死亡隐藏和复活恢复均正常。

## 2026-08-26 - V1 联机玩家死亡表现与生命 UI 修正

问题：

- 服务端已经输出玩家受伤和死亡日志，但客户端血条没有变化。
- 玩家死亡后根实体仍在场景中，残留环绕武器可能继续触发攻击，表现为“尸体还在打人”。

分析与实现：

- 单机的正确死亡模型不是立即销毁玩家实体：`ProcessDamageThisFrameSystem` 启用 `CharacterDead`，`CharacterDeathSystem` 保存并移除 `PhysicsCollider`，移动和武器系统通过 `WithNone<CharacterDead>()` 停止工作；玩家根实体保留，便于复活或本局失败逻辑继续读取。
- 联机服务端的 `RoomPlayer.CurrentHp/IsDead` 已随 `G2C_PlayerSnapshotMessage` 广播。客户端 `FantasyNetworkEcsBridge` 先复制为 `NetworkPlayerPosition`，`NetworkPlayerHealthSyncSystem` 再写入 `CharacterCurrentHp`、`CharacterMaxHp` 和 `CharacterDead`。
- `PlayerStatusBridge` 本来就读取本地玩家 ECS 的 `CharacterCurrentHp`，因此 UI 不需要添加“网络血条”第二套逻辑；修正同步数据来源后，原有 `PlayerStatusView` 会自动刷新血条。
- 网络玩家加入 `NetworkRoomPlayer` 后跳过本地 `PlayerRespawnSystem`，避免客户端复活计时器擅自把服务端判定的死亡恢复成存活。
- 身份绑定系统同步修正为“无效网络身份不添加 `NetworkRoomPlayer`，断线时移除它”，避免单机玩家被误识别为联机玩家而跳过本地复活。
- 网络死亡时清空移动方向、物理速度、`NetworkEnemyHitIntent` 和 `NetworkWeaponFireIntent`，并启用 `PlayerGameOver`，交给已有 `RestartPanelBridge` 显示失败界面。
- `CircleBulletWeapon` 的物理触发 Job 增加拥有者死亡检查，避免环绕实体尚未清理时继续造成单机伤害或发送联机命中意图。
- `NetworkEnemyHitSender` 和 `NetworkWeaponFireSender` 增加发送前死亡检查，覆盖 ECS 死亡同步与 MonoBehaviour `Update` 的同帧时序，清理残留 Buffer 后直接返回。
- 同时修复了本次环绕武器改动中 `deadLookup` 的重复声明和缺失声明，`Assembly-CSharp.csproj` 构建结果为 0 警告、0 错误。

验证计划：

1. 启动服务端，两个客户端进入同一局，确认服务端打印 `Enemy damaged player` 时本地 HUD 血条同步下降。
2. 让一名玩家 HP 归零，确认客户端出现 `[FantasyNetHealth] ... Dead=True`，玩家停止移动和攻击，失败面板显示。
3. 观察服务端不再收到死亡玩家新的命中/开火请求；实体仍可见是预期的单机一致行为，但不再参与移动、碰撞和攻击。

本条记录描述的是复活接入前的死亡修正；随后已在本文件的“V1 联机玩家 3 秒复活”记录中补充服务端权威复活倒计时。队友救援和复活次数仍未实现。

## 2026-08-26 - V1 联机玩家 3 秒复活

用户确认联机死亡应与单机一致：死亡视觉消融，DeathPanel 显示倒计时，时间到后玩家重新显示并恢复操作。

实现：

- `OuterMessage.proto` 的 `PlayerPositionState` 新增 `RespawnTicksRemaining`，并重新运行 `ECSSurvioursServer/Tools/ProtocolExportTool/Run.bat` 对应的导出命令；生成代码没有手工修改。
- 服务端 `RoomPlayer` 增加倒计时字段。玩家死亡时按 `3 秒 / (1/30 秒)` 写入 90 Tick；`PlayerMovementSimulationRunner` 每个固定 Tick 递减，归零时恢复满 HP、清除 `IsDead`、回到服务端出生位并输出 `Player respawned`。
- `PlayerSnapshotBroadcastHelper` 将倒计时加入每个玩家的完整位置/生命快照，因此客户端不需要额外的复活 RPC 或本地计时器。
- `NetworkPlayerHealthSyncSystem` 收到死亡快照时保持 `CharacterDead`，让已有 `CharacterDissolveSystem` 驱动视觉消融；收到存活快照时重置 `CharacterDissolveAmount/State`、关闭 `CharacterDeathHandled` 并恢复死亡时保存的 `PhysicsCollider`。
- `PlayerDeathPanelBridge` 复用 DeathPanel 现有 TMP 文本显示 `You Dead` 和服务端倒计时；联机倒计时读取 `NetworkPlayerPosition.RespawnTicksRemaining`，单机仍读取 `PlayerRespawnState`。
- 联机玩家不再设置 `PlayerGameOver`，死亡等待显示普通 DeathPanel，复活快照到达后面板自动隐藏；RestartPanel 不再错误地把一次可复活死亡当成本局失败。

验证计划：

1. 启动服务端和两个客户端，进入 Playing 后让敌人击杀一名玩家。
2. 观察该客户端血条归零、玩家模型消融、DeathPanel 显示 3/2/1 倒计时；另一客户端看到同样的远端消融。
3. 约 3 秒后确认服务端输出 `[Combat] Player respawned`，双方玩家模型恢复，血条回满，碰撞、移动和武器重新有效。

当前没有加入复活次数和队友救援；3 秒自动复活是本阶段固定规则。

## 2026-08-26 - V1 联机生命表现链路补强

测试发现服务端死亡日志正确，但客户端可能出现血条不变、DeathPanel 不显示、玩家模型不消失。原因是本地玩家是异步实例化的，健康系统只等待 `NetworkRoomPlayer` 身份组件，身份绑定与首份生命快照可能存在一帧时序差；同时视觉消融依赖渲染子实体的 MaterialProperty 传播，不能把“根实体已死亡”当成“模型一定不可见”。

修正：

- `NetworkPlayerHealthSyncSystem` 保留已绑定 `NetworkRoomPlayer` 的正常路径，并使用 `NetworkPlayerIdentity + LocalPlayerTag` 兜底应用本地玩家快照，确保 `CharacterCurrentHp`、`CharacterDead` 和 `PlayerGameOver` 状态落到本地实体。
- 同步生命状态时遍历玩家 `LinkedEntityGroup`：死亡显式禁用所有视觉子实体，复活显式启用并将子实体 `CharacterDissolveAmount` 设回 0。玩家根实体仍保留，DeathPanel 仍可查询 `PlayerTag`。
- 原有 Shader 消融系统继续运行，用于保留单机的平滑消融效果；显式禁用是网络表现的最终兜底，不替代服务端死亡判定。
- `PlayerDeathPanelBridge` 继续监听本地 `CharacterDead`，读取服务端 `RespawnTicksRemaining` 更新 DeathPanel 倒计时。

待验证：重新启动 Unity 并运行双客户端，确认 Console 出现 `[FantasyNetHealth] 玩家生命已应用`，血条下降、DeathPanel 显示、模型隐藏，3 秒后血条回满、模型恢复。

## 2026-08-26 - V1 联机敌人攻击与玩家生命状态同步

目标：

- 在保留单机三类敌人行为差异的前提下，让服务端权威计算敌人对玩家的伤害。
- 将玩家生命状态同步给每个客户端，避免客户端各自计算出不同的 HP。

单机规则分析：

- 普通近战敌人使用 Unity Physics 接触事件，按 `EnemyAttackData.CoolDownTime` 限制重复攻击，并向玩家 `DamageThisFrame` Buffer 写入接触伤害。
- 远程敌人在 `AttackRange` 内按冷却生成一枚朝向玩家的子弹；子弹沿直线移动，命中玩家后写入伤害并销毁。
- Boss 复用近战接触攻击，同时按 `BarrageCooldown` 发射 `BarrageBulletCount` 枚环形弹幕；弹幕复用远程敌人子弹的移动和命中链路。

实现：

- 新增 `Server/Hotfix/Enemy/EnemyAttackSimulation.cs`，在 `EnemySimulationRunner` 的固定 Tick 中执行三类敌人攻击。
- 普通敌人使用接触距离 `1.05` 和 1 秒冷却；远程敌人使用攻击范围 10、伤害 10、冷却 1.5 秒、速度 8 和寿命 8 秒；Boss 使用 40 点接触伤害、1 秒接触冷却，以及 8 枚、15 点伤害、3 秒冷却的环形弹幕。
- 新增服务端 `EnemyProjectile` Entity，仅保存服务器端飞行和命中所需的纯数值，不代表客户端视觉子弹。
- `RoomPlayer` 新增 `MaxHp`、`CurrentHp`、`IsDead`，从 100 HP 初始化；死亡后清空移动输入。
- `G2C_PlayerSnapshotMessage` 的 `PlayerPositionState` 新增 `MaxHp`、`CurrentHp` 和 `IsDead`，复用已有位置快照完成生命同步。
- 客户端 `NetworkPlayerHealthSyncSystem` 将快照生命应用到 `CharacterMaxHp`、`CharacterCurrentHp` 和 `CharacterDead`，网络 Handler 仍只保存纯值数据。
- 按协议先修改 `OuterMessage.proto`，再运行协议导出器；客户端、服务端生成代码均已更新。

验证：

- `Server/Entity/Entity.csproj`、`Server/Hotfix/Hotfix.csproj`、`Server/Main/Main.csproj` 和 `Assembly-CSharp.csproj` 均构建成功，0 警告、0 错误。
- 尚未启动服务端；仍需 Unity 双客户端实测敌人攻击间隔、远程子弹命中、Boss 双重攻击和玩家死亡表现。

## 2026-08-25 - V0 单机角色与武器选择闭环

目标：

- 让单机流程先完成“选择角色和初始武器”，再进入正式 GameScene；联机角色选择、准备和房主确认暂不接入本轮。

改动：

- `MainPanel` 的单机开始按钮改为调用 `MyScenenManager.LoadCharacterSelectSceneAsync()`；场景地址和 YooAsset 加载细节仍集中在场景管理器。
- `UIManager` 新增 `UiPanelId.CharacterSelect`，进入 `CharacterSelectScene` 后隐藏主菜单和房间面板，并从 `UIPrefab` 包动态创建 `CharacterAndWeaponSelectPanel` 到持久化 `GlobalCanvas`。
- `CharacterAndWeaponSelectPanel` 根据 Inspector 的角色和武器卡列表创建 `CharacterSelectSlot`、`WeaponSelectSlot`；Slot 通过 `IPointerClickHandler` 通知父面板，由父面板统一刷新 `BeSelected`，默认选择第一项。
- 新增 `SinglePlayerSelectionState`。它只保存“这次进入 GameScene 要使用的角色下标和 WeaponId”，用于跨场景传值；退出或再次打开选择界面会回到默认选择，不是玩家存档或网络身份。
- `PlayerSpawnAuthoring` 将可选角色 prefab 转为 `PlayerPrefabOption`，并将武器卡 SO 的基础数值、子弹/领域 Entity Prefab 和 WeaponId 转为 `PlayerWeaponOption`。这一步发生在 Baker 阶段，因此正式运行时的 ECS System 不读取 ScriptableObject。
- `PlayerSpawnSystem` 在 `EntityPrefabReference` 异步加载完成后，根据选择的角色下标实例化对应 ECS 玩家预制体；随后移除该角色默认的其它武器组件，再写入被选武器所需的组件和辅助 Buffer/冷却组件，保证一名玩家只有本次选择的初始武器。
- `EntityScene` 和选择面板当前都配置为两名角色、三种武器卡，保证 UI 下标和 ECS 候选项顺序一致。
- `CharacterSelectScene.unity` 已加入 YooAsset `Scene` 包收集器；否则 C# 虽能请求 `CharacterSelectScene` 地址，但模拟构建不会产出该场景资源。

验证：

- 新建 `SinglePlayerSelectionState.cs` 后，当前 Unity 生成的 `Assembly-CSharp.csproj` 尚未收录该文件。命令行构建因此会报“找不到 SinglePlayerSelectionState”，这反映的是 Unity 尚未刷新外部工程文件，不是已收录脚本后的编译结论；不手动修改 Unity 自动生成的 `.csproj`。
- 已为该新脚本补齐 `.meta` 文件。Unity 下次导入后会重新生成 C# 工程文件，此时应以 Unity Console 的真实编译结果作为本轮代码验证。
- 尚未启动或停止 Fantasy 服务端，也未修改 `.proto` 或导出协议文件。
- 仍需在 Unity Play Mode 验收：从 MainScene 单机开始进入选择场景，点击各 Slot 后选中框正确切换，分别验证两名角色与三种武器进入 GameScene 后的模型和武器表现，并检查 HUD、相机、输入、波次和敌人逻辑未回归。

## 2026-08-25 - V1 联机敌人同步第一阶段

目标：

- 将敌人的生成权从客户端本地波次系统转移到服务端，避免两个客户端各自随机生成不同敌人。

改动：

- 新增服务端 `Server/Entity/Enemy/Enemy.cs`，用 Fantasy `Enemy` Entity 保存 `EnemyId`、类型、位置和旋转。
- 新增服务端 `Server/Hotfix/Enemy/` 模块，维护服务端波次规则、敌人生成循环和敌人快照广播。
- 新增 `G2C_EnemySnapshotMessage` 和 `EnemyState` 协议；服务端只广播状态，客户端不能提交敌人最终位置。
- Unity 新增 `FantasyNetScripts/Enemy/G2C_EnemySnapshotMessageHandler.cs`，校验当前 Session/Room 后复制敌人纯值快照。
- `FantasyNetworkManager` 新增敌人快照缓存，`FantasyNetworkEcsBridge` 将它复制到 ECS Buffer。
- `NetworkEnemySpawnSystem` 根据 `EnemyType` 注册表创建/更新/清理客户端远端敌人实体。
- 远端敌人移除本地 `EnemyTag`、攻击组件和物理组件，当前只负责显示服务端生成结果，不参与本地战斗。
- `EnemyWaveSystem` 和旧 `EnemySpawnSystem` 在网络身份有效时停止本地生成；没有网络身份时保持单机逻辑不变。

当前服务端配置暂时手动对应 `EnemyWaveConfigSO` 的前三波：普通敌人、远程敌人和 Boss。第一阶段只生成第一波，敌人移动、受伤、死亡、波次切换和掉落同步属于后续阶段。

代码教学补充：

- 为 `NetworkEnemySpawnSystem` 按执行顺序补充详细中文注释，解释网络身份校验、快照 EnemyId 集合、`EntityCommandBuffer`、预制体映射、已有实体更新、新实体创建和 LinkedEntityGroup 清理。
- 明确 `EnemyWaveConfigSO` 在联机时只提供客户端预制体注册表，服务端 `EnemySimulationRunner` 才决定每个房间的生成时间和数量。

## 2026-08-25 - V1 联机敌人服务端移动

- `EnemySimulationRunner.RunTick` 在每个 Playing 房间中先执行 `MoveEnemies`，再生成敌人并广播快照。
- 每个 `Room` 的敌人只从自己的 `Members` 中寻找最近玩家，因此多个房间即使处于不同阶段，也不会互相影响。
- 服务端使用 `MoveSpeed=3` 按固定 Tick 计算敌人位移；客户端不参与敌人移动决策。
- 复用 `G2C_EnemySnapshotMessage` 发送移动后的坐标与 `RotationY`，没有修改协议结构。

修正：

- 对照单机 `EnemyMoveToPlayerJob` 与 `RangedEnemyMoveJob` 后，取消普通敌人和 Boss 的统一停止距离；它们会持续追向玩家。
- 只有远程敌人使用 `RangedStoppingDistance=5`，与 `YuanChengEnemy.prefab` 的 `StoppingDistance=5` 对应；距离过近时会后退，和单机逻辑一致。

当前边界：服务端敌人移动和客户端远端敌人插值已经接入。敌人受伤、死亡、波次切换和掉落仍未接入。

显示高度修正：

- 服务端 `Enemy.PositionY` 继续表示脚底所在的地面高度，不能为了模型显示修改它，否则会污染移动和目标距离计算。
- 客户端 `NetworkEnemySpawnSystem` 在第一次实例化和每次快照更新时，统一调用 `NetworkEnemyPresentationConstants.ToPresentationPosition`，将模型根节点抬高 `1.02`。
- 因此网络协议中的权威位置仍是地面坐标，只有 Unity ECS 的表现 Transform 使用抬高后的坐标；和远端玩家的处理方式一致。

移动表现与分离修正：

- 服务端敌人快照当前为 10Hz，客户端新增 `NetworkEnemyInterpolationState`，保存上一目标和最新目标，在渲染帧中使用位置 Lerp 与旋转 Slerp 过渡。
- 快照接收系统只更新插值目标，不再每次直接覆盖远端敌人 Transform；第一份快照仍直接定位，避免敌人从临时出生点飘过去。
- Fantasy 服务端 Entity 不会因为拥有一个 Unity `PhysicsCollider` 字段就自动产生物理碰撞，因此服务端在每个固定 Tick 移动后，按敌人/玩家水平占位半径显式分离重叠对象。
- 当前分离半径与敌人、玩家胶囊半径约 `0.5` 对应；它是服务端规则，客户端只显示服务端广播后的最终位置。

教学要点：

- 服务端的 `Enemy` 是 Fantasy 服务端 Entity，不是 Unity ECS Entity；它保存的是游戏规则认可的权威状态。
- 客户端收到快照后必须复制为普通 C# 数据，再交给 ECS；网络回调不能直接在后台线程修改 ECS 结构。
- 快照表示“当前仍存在的全部敌人”。后续某个 `EnemyId` 从快照消失时，客户端即可销毁对应显示实体。

## 2026-08-25 - V0 初始武器改为武器卡 Inspector 配置

背景：

- 原来的玩家 Baker 通过代码固定查找 `WeaponIds.CircleBulletWeapon`，因此只能用环绕武器作为初始武器。
- `WeaponCard` 下的武器卡已经拥有 `WeaponDefinition` 引用，但初始武器流程没有复用这个入口。

改动：

- `PlayerAuthoring` 新增 `InitialWeaponCard` 字段，类型为 `UpgradeCardDefinition`。
- Baker 读取 `InitialWeaponCard.WeaponDefinition`，根据 `StraightBulletWeaponDefinitionSO`、`CircleBulletWeaponDefinitionSO` 或 `AreaBulletWeaponDefinitionSO` 生成对应 ECS 武器组件。
- 直线、环绕和领域武器的数值与预制体仍来自各自 `WeaponDefinitionSO`，碰撞过滤器由 Baker 根据 `Enemy` Layer 统一创建。
- `Player.prefab` 和 `EntityScene` 默认引用 `CircleBulletWeapon.asset`，因此当前默认玩法保持不变。
- 保留 `WeaponAndBulletSO` 字段，供现有卡牌 Baker 校验武器定义是否属于项目武器总表；初始武器选择不再依赖字符串 `WeaponId`。

教学要点：

- `UpgradeCardDefinition` 是“玩家获得哪把武器”的卡牌配置；`WeaponDefinitionSO` 是“这把武器如何工作”的基础数值和预制体配置。
- Baker 在 SubScene 烘焙时把 ScriptableObject 数据转换成 ECS `IComponentData`。运行时武器系统读取 ECS 组件，不直接读取 Inspector 资产。
- 以后更换初始武器时，只需要在 `PlayerAuthoring.InitialWeaponCard` 拖入另一张武器卡，不能把生成的 ECS 组件当作 Inspector 配置直接修改。

验证：

- 已静态检查三种武器的字段映射、预制体引用和现有场景默认引用。
- 修正 `Player.prefab` 和 `EntityScene` 的 `InitialWeaponCard` 引用，确保它指向 `CircleBulletWeapon.asset` 的资源 GUID，而不是 `UpgradeCardDefinition.cs` 的脚本 GUID。
- 尚未在 Unity 中重新烘焙并运行验证；需要分别测试环绕、直线和领域初始卡，确认对应武器系统正常工作。

## 2026-08-25 - V1 - YooAsset 模拟构建复用与 PlayMode 资源释放

问题：
- 每次进入 PlayMode 都直接执行 `EditorSimulateBuildInvoker.Build`，会反复改写 `Bundles/<平台>/<包>/Simulate`，多编辑器测试时容易出现构建结果不一致或文件占用竞争。
- 退出 PlayMode 时只同步调用 `YooAssets.Destroy()`，资源包异步操作和 Unity 原生资源可能还没有完成收尾，下一次启动偶发读取到旧状态。

改动：
- `YooAssetManager.GetEditorSimulatePackageRoot` 以工程路径、包名、构建目标和 `Assets` 依赖指纹作为缓存条件；同一编辑器会话且资源没有变化时复用已有模拟包，不再重复构建。
- 资源依赖发生变化、缓存目录缺失或模拟包文件不完整时自动重新构建，因此修改并保存资源后不会继续使用旧模拟清单。
- 新增 `YooAssetManager.ShutdownAsync`，先等待每个已初始化包的 `DestroyPackageAsync`，再销毁总驱动，额外等待两帧并执行 `Resources.UnloadUnusedAssets`。
- `AssetLauncher` 只由真正拥有资源系统的实例触发退出清理，避免场景中的重复启动器误关闭全局 YooAsset。
- `ResetForNewRuntime` 保留为进入新一轮 PlayMode 的同步兜底，兼容 Domain Reload 开启和关闭两种编辑器设置。

验证：
- 已完成源码检查；需要在 Unity 中连续停止/进入 PlayMode，并在原工程和 ParrelSync 克隆工程同时测试，确认第二次进入出现“复用 YooAsset 编辑器模拟构建”日志，且不再出现模拟文件占用错误。

## 2026-08-25 - V1 - 优化本地预测回滚的微小回拉

现象：
- 双客户端位置基本一致，但本地玩家在移动时偶尔出现频繁的细小回拉，画面有抽动感。

原因：
- 旧逻辑先比较“本地预测位置”和“服务端原始位置”。服务端位置天然落后一个网络往返时间，即使客户端把尚未确认输入重放后已经接近正确位置，也会被误判为需要校正。
- 旧逻辑在误差超过阈值后直接写入校正位置，微小的权威差异会表现为硬回拉。

改动：
- `NetworkLocalPlayerPredictionSystem` 先计算“服务端权威位置 + 尚未确认输入重放”的 `reconciledPosition`，再用它与本地预测位置比较。
- 误差小于阈值时只消费快照，不修改本地玩家位置；网络延迟造成的正常落后不会再触发校正。
- 误差确实较大时，使用短时间平滑靠拢替代瞬间硬覆盖，同时保留服务端权威校正和输入重放能力。
- 新增 `CorrectionSmoothingSharpness`，仅控制本地表现收敛速度，不改变服务端移动速度、固定 Tick 或协议。

验证：
- 需要在两个客户端持续直线移动、反复改变方向，并观察本地玩家是否不再频繁微小回拉。
- 仍需测试真正的大偏差场景，例如短暂卡顿、切换输入方向或人为增加网络延迟，确认偏差能够在短时间内重新收敛。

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
- 服务端依赖后续已从本机NuGet缓存恢复，并完成 `net8.0`、`net9.0`、`net10.0` 三个目标的构建验证，0 个警告、0 个错误。

下一步：
- 服务端已成功启动并确认KCP监听 `127.0.0.1:20000`；接下来在Unity测试场景添加连接脚本，并在连接成功后单独调用测试RPC。ECS接入放在连接和请求响应验证之后。

## 2026-08-21 - V1步骤6 - Unity客户端连接测试脚本

完成内容：
- 新增 `Assets/Scripts/FantasyNetScripts/FantasyNetworkConnectionTest.cs`。
- 默认目标是本地KCP服务端 `127.0.0.1:20000`，使用Fantasy.Unity 2026.1.1001 的 `Runtime.Connect` API。
- 连接成功、失败、断开均输出带 `[FantasyNetTest]` 前缀的Unity Console日志；连接成功回调到达前，`IsConnected` 始终为 `false`。
- 启用Fantasy提供的心跳，避免测试连接建立后因空闲而超时。

教学要点：
- `Runtime.Connect` 返回代表“连接已发起”的 `Session`，但KCP握手仍在异步进行；必须等 `OnConnectComplete` 回调才能把它视为已连接。
- 脚本用 `isConnecting` 阻止握手期间重复发起连接，避免产生多条并行Session。
- 此脚本暂时不引用ECS组件，也不发送测试RPC；它只验证网络层的最小连接职责。

验证：
- 已根据本机Fantasy.Unity源码确认 `Runtime.Connect` 的参数和KCP枚举用法。
- 外部 `dotnet build ECSSurviours.sln --no-restore` 被Unity自动生成工程缺失的 `Temp/obj/.../project.assets.json` 阻断，未进入脚本编译阶段；需要由Unity重新生成工程并在Editor内完成最终编译验证。

下一步：
- 步骤7：在 `FantasyNetTestScene` 创建唯一的测试对象并挂载本脚本，随后在Unity Play Mode确认连接成功日志。

## 2026-08-21 - V1步骤6-7 - Unity KCP 连接验证通过

验证结果：
- 已在 `FantasyNetTestScene` 挂载 `FantasyNetworkConnectionTest` 并进入 Unity Play Mode。
- Unity Console 依次输出 Fantasy 初始化完成、连接请求已创建、`Connection established successfully`、心跳启动和 `[FantasyNetTest] 连接成功`。
- 客户端已通过 KCP 连接本地服务端 `127.0.0.1:20000`，并成功启动 2 秒间隔的心跳。

结论：
- 客户端 Fantasy.Unity 初始化、KCP 协议、地址与端口配置、服务端监听、Session 建立和心跳链路均已验证。
- 此步骤只证明“连接存在”，尚未证明应用层的请求、Handler 和响应链路；下一步单独发送 `C2G_TestRequest` 验证完整 RPC 往返。

## 2026-08-21 - V1步骤8-9 - 最小 RPC 请求/响应验证通过

完成内容：
- `FantasyNetworkConnectionTest` 在 `OnConnectComplete` 后调用生成的 `session.C2G_TestRequest(testTag)`，并用 `await` 等待 `G2C_TestResponse`。
- 请求只会在一次连接中发送一次；客户端读取响应字段后，通过 `using` 将消息对象归还给 Fantasy 对象池。
- 服务端 `C2G_TestRequestHandler` 记录收到的请求，并把 `Server received: {request.Tag}` 写入响应。`MessageRPC` 基类在 Handler 结束后自动发送响应。

验证证据：
- 服务端日志：`[FantasyNetTest] Received C2G_TestRequest: Tag=Unity RPC test`。
- Unity Console：`[FantasyNetTest] 收到测试响应: Tag=Server received: Unity RPC test, ErrorCode=0`。
- `ErrorCode=0` 说明框架未报告 RPC 处理错误；请求到达、Handler 执行、响应回传和客户端 await 恢复均已验证。

教学要点：
- `session.C2G_TestRequest(testTag)` 是协议导出器生成的强类型助手方法。它等价于“从对象池创建 `C2G_TestRequest`、填写 `Tag`、调用 `session.Call`、将 `IResponse` 转为 `G2C_TestResponse`”。
- 它不是 `new C2G_TestRequest(testTag)` 的简写：本项目的消息对象没有这种构造函数，而是使用 `C2G_TestRequest.Create()` 取得可复用对象。
- 业务代码优先调用生成的强类型方法。这样调用方能在编译期得到正确的请求、响应类型和字段提示，不必重复创建消息和手写类型转换。

下一步：
- 步骤10：在不把 `Session` 放进 Burst Job 的前提下，设计第一个 Unity ECS 网络桥接组件，用于表达连接状态或网络玩家 ID。

## 2026-08-21 - V1步骤10 - ECS 网络连接状态桥接

目标：
- 让 Unity ECS 能读取连接阶段，同时保持 Fantasy `Session` 完全留在网络主线程层。

新增内容：
- `Assets/Scripts/FantasyNetScripts/NetworkConnectionState.cs`：定义 `Disconnected`、`Connecting`、`Connected` 三种状态，以及包含状态和目标端口的纯 ECS 单例数据 `NetworkConnectionState`。
- `Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs`：主线程 MonoBehaviour Bridge；读取 `FantasyNetworkConnectionTest` 的公开状态，并创建、更新和销毁唯一的 `NetworkConnectionState` ECS 实体。
- `FantasyNetTestScene/NetWorkTest`：同时挂载连接脚本和 ECS Bridge。Bridge 未在 Inspector 中强制保存引用时，会从同一 GameObject 自动取得连接脚本。

架构边界：
- `Session`、请求、响应和心跳仍由 `FantasyNetworkConnectionTest` 管理，绝不写入 `IComponentData`。
- ECS 只收到可复制的值：连接枚举和端口。因此未来 Burst Job、ECS 系统或调试 UI 可以安全读取 `NetworkConnectionState`。
- 网络玩家 ID 此时尚未加入，因为服务器还没有登录/入房流程来分配可靠的玩家身份；不能用本地随机值冒充网络身份。

验证方法：
1. 打开 `FantasyNetTestScene`，确保服务端仍运行，再进入 Unity Play Mode。
2. Unity Console 应按阶段出现 `[FantasyNetEcs] ECS 连接状态已更新: Disconnected`、`Connecting`、`Connected`；实际首条日志可能因 Unity 帧时序而从 `Connecting` 开始。
3. 原有 `[FantasyNetTest] 连接成功` 与 `[FantasyNetTest] 收到测试响应` 日志仍应出现。
4. 停止 Play Mode 后不应出现 ECS World 已释放或重复销毁的异常。

验证状态：
- 已完成脚本与场景引用的静态检查。
- `dotnet build Assembly-CSharp.csproj --no-restore` 仍被 Unity 自动生成工程缺少 `Temp/obj/Assembly-CSharp/project.assets.json` 阻断，未能替代 Unity Editor 编译；以本步骤的 Unity Play Mode 验证为准。
- Unity Play Mode 已验证：Console 在 `16:10:56` 依次输出 `[FantasyNetEcs] ECS 连接状态已更新: Connecting` 与 `[FantasyNetEcs] ECS 连接状态已更新: Connected`。说明 Fantasy 连接成功回调、Bridge 主线程读取和 ECS 状态写入均正常。

## 2026-08-21 - 网络代码注释约定

约定：
- 后续新增或修改的手写网络代码，每个方法前都添加面向学习的 XML 注释，至少说明职责、执行时机、关键原因或生命周期边界。
- 注释用于解释设计决策，不重复代码表面行为。
- Fantasy 协议导出器生成的文件不手工修改；需要影响其注释或内容时，修改 `.proto` 或导出器模板后重新导出。

## 2026-08-21 - V1联机稳定性 - Play Mode 生命周期与心跳诊断

问题：
- KCP 连接成功一段时间后收到服务器的 Disconnect；停止再进入 Unity Play Mode 后无法重新连接，只有重启 Unity 才恢复。
- 启用 `Enable Receive Message Json Log` 后没有看到持续的 `PingResponse`，因此无法仅靠该日志判断心跳是否工作。

原因：
- `ProjectSettings/EditorSettings.asset` 已启用 Enter Play Mode Options，且选项值为 `3`：关闭 Domain Reload 和 Scene Reload。这样进入下一次 Play Mode 时，C# 静态字段、场景对象字段和 `Start` 生命周期都可能保留上一轮状态。
- Fantasy 的 `Runtime` 是静态入口，内部持有 Scene、Session 和连接回调。旧状态不清理时，新一轮连接会与旧 Runtime 状态互相干扰。
- Fantasy 的 `DebugClientMessageScheduler` 会刻意跳过 `OuterPingResponse` 的 JSON 输出，避免心跳每两秒刷屏。因此没有这条日志不表示 Ping 没有发出或服务器没有响应。
- 服务端 `Fantasy.config` 的 `idleTimeout` 原为 8000 ms；客户端心跳间隔为 2000 ms，Editor 短暂卡顿、断点或计时器抖动就可能使服务端空闲检查主动移除 Session。

改动：
- `FantasyNetworkConnectionTest` 使用 `SubsystemRegistration` 在每次进入 Play Mode 前调用 `Runtime.OnDestroy`，兼容 Domain Reload 开启和关闭两种模式。
- 同一脚本使用 `AfterSceneLoad` 查找场景中的连接测试对象，重置其本地状态并只启动一次连接；这补足了关闭 Scene Reload 时不会再次执行 `Start` 的生命周期缺口。
- 连接流程增加 Play Mode 世代号，上一轮尚未完成的异步操作不能回写新一轮的连接状态。
- 新增每 5 秒一次的 `[FantasyNetHeartbeat]` 日志，输出 `Ping`、距上次成功心跳响应的时间、客户端超时阈值。该日志读取 `SessionHeartbeatComponent` 已维护的数据，不额外发送任何网络包。
- 服务端 `Fantasy.config` 将 `idleTimeout` 调整为 60000 ms，保留 5000 ms 检查间隔。该值是本地开发容错配置，不是正式上线的最终安全策略。

验证步骤：
1. 重新构建并重启服务端，确认启动日志显示 `Current session idle timeout:60000`。
2. 进入 `FantasyNetTestScene` 的 Play Mode，确认连接与最小 RPC 仍成功。
3. 保持运行至少 70 秒。每 5 秒应有一条 `[FantasyNetHeartbeat]`，其中“距上次成功响应”通常小于一个心跳间隔加一帧抖动；本机 Ping 可能显示 0 ms，这是正常的毫秒取整结果。
4. 连续执行“停止 Play Mode -> 再次进入 Play Mode”至少三次。每一轮都应重新出现“连接请求已创建”“连接成功”和 RPC 响应，无需重启 Unity。

学习要点：
- Domain Reload 决定静态 C# 数据是否清零；Scene Reload 决定场景对象和 `Awake/Start` 是否重新执行。为了加快迭代而关闭它们后，开发者必须主动重置所有静态运行时状态。
- 心跳不是玩法业务消息，而是连接活性检测。它的成功标准不是 Console 是否刷出响应 JSON，而是客户端的最近成功响应时间持续刷新，且两端都没有触发超时断开。

## 2026-08-21 - V1联机稳定性 - 后台运行与测试脚本精简

改动：
- 已在 Unity Project Settings 开启后台运行；`FantasyNetworkConnectionTest` 也在每次进入 Play Mode 时执行 `Application.runInBackground = true`，作为代码层的兜底。
- 移除连接测试脚本中的 Play Mode 世代号、额外启动标记和每帧日志计时字段。当前测试场景只有一个连接对象，已有 `isConnecting` 与 `IsConnected` 足以阻止 `AfterSceneLoad` 和 `Start` 造成的重复连接。
- 心跳诊断仍保留，但改用 Unity `InvokeRepeating` 每 5 秒触发，不再在每帧 `Update` 中比较时间。

取舍：
- 精简后不再专门忽略上一轮 Play Mode 尚未返回的异步 RPC；当前阶段只验证单一测试连接，这个边缘防护的复杂度不值得保留。
- 保留 `Runtime.OnDestroy` 和 `AfterSceneLoad`，因为它们直接处理关闭 Domain Reload/Scene Reload 时无法重新连接的已验证问题。

## 2026-08-21 - V1房间步骤1 - 创建房间协议与导出

目标：
- 在实现房间业务前，先建立客户端和服务端共同使用的“创建房间”通信契约。

完成内容：
- 在 `Tools/NetworkProtocol/Outer/OuterMessage.proto` 定义 `C2G_CreateRoomRequest` 与 `G2C_CreateRoomResponse`。
- 请求字段为 `RoomName` 和 `MaxPlayerCount`；V1 服务端后续会把人数限制为 2，但协议预留该字段以支持后续可配置人数。
- 响应字段为服务器生成的 `RoomId`、临时 `PlayerId`、最终确认的房间名称和人数上限；`IResponse` 由 Fantasy 自动附带 `ErrorCode`。
- 运行 Fantasy 协议导出器，已在服务端 `Server/Entity/Generate/NetworkProtocol` 和 Unity `Assets/Scripts/FantasyNetScripts/Generate/NetworkProtocol` 同步生成消息、opcode 与客户端 `Session.C2G_CreateRoomRequest(roomName, maxPlayerCount)` 助手方法。

教学要点：
- `.proto` 是协议的唯一权威来源；生成的 C# 文件不能手改。字段编号代表网络传输中的字段身份，已经使用的编号不能重排或改作其他含义。
- `RoomId` 和 `PlayerId` 由服务端分配。客户端只能请求“创建房间”，不能自行声明自己属于哪个房间或使用哪个玩家 ID。
- 本步骤只建立通信语言，尚未创建任何内存房间，也没有 Unity 房间 UI；下一步再实现服务端 `C2G_CreateRoomRequestHandler` 和最小房间状态。

验证：
- 导出器成功完成。
- 已检查客户端与服务端生成文件均包含相同的消息字段和 opcode；客户端已生成强类型 RPC 助手。

## 2026-08-21 - V1房间步骤2 - 服务端最小房间创建

目标：
- 让 `C2G_CreateRoomRequest` 首次真正创建服务端权威房间，而不是仅返回测试文本。

完成内容：
- 新增 `Server/Entity/Room/RoomManagerComponent`，作为 Gate Scene 上的房间注册表，维护 `RoomId -> Room` 与 `SessionId -> RoomId` 两份索引。
- 新增 `Room` 与 `RoomPlayer` 实体。它们的 Fantasy Entity Id 分别作为临时 `RoomId`、`PlayerId`，由服务端 ID 工厂生成；创建者被登记为房主且初始未准备。
- 新增 `RoomErrorCode`：空/非法房间名、非 V1 双人上限、同一 Session 重复创建房间均作为可预期业务失败写入 `ErrorCode`。
- 新增 `Hotfix/Room/RoomManagerComponentExtensions` 与 `C2G_CreateRoomRequestHandler`。处理器只从当前 `Session` 建立成员身份，不接受客户端声明的 RoomId 或 PlayerId。
- V1 仅接受 `MaxPlayerCount=2`；协议继续保留该字段，供后续扩展可配置人数时使用。

教学要点：
- `Session` 是当前网络连接，`RoomPlayer.Id` 才是服务器分配给房间成员的临时 PlayerId。后续每条玩家操作都会由 Session 反查 RoomPlayer，因此客户端无法借由填写其他 PlayerId 操作他人。
- `RoomManagerComponent` 挂在 Fantasy Scene，而不是静态全局变量。这样房间状态跟随服务端 Scene 生命周期，后续拆分 Room Scene 或多进程时仍有清晰的归属边界。
- V1 当前房间状态只在内存中保存；服务端重启会清空房间。这符合尚未实现账号持久化和断线重连的阶段范围。

验证：
- `dotnet build Server/Hotfix/Hotfix.csproj --no-restore` 通过，0 个警告、0 个错误。
- `Main` 构建被正在运行的服务端占用 `Main.dll` 阻断，尚需停止服务端后重新构建并启动，再由下一步 Unity 调用创建 RPC 验证。

## 2026-08-21 - V1房间步骤2验证 - Unity按钮请求到达服务端

验证结果：
- 已停止旧服务端并重新构建、启动 `Main`，当前运行进程已经加载最新房间 Handler。
- Unity 进入游戏后点击 `BtnCreateRoom`，服务端输出 `[Room] Created` 日志。
- 日志包含服务器生成的 `RoomId`、房主的 `OwnerPlayerId`、房间名称和 `MaxPlayers=2`，说明请求已到达 Handler，房间和房主 `RoomPlayer` 已成功写入服务端内存注册表。

当前结论：
- 已确认“客户端按钮 -> 创建房间请求 -> 服务端创建房间”的方向正常。
- 当时尚需以 Unity Console 中的创建响应日志确认完整 RPC 往返；该项已在下面的端到端验收记录中完成。

## 2026-08-21 - V1房间步骤2验收完成 - 创建房间 RPC 端到端通过

验证结果：
- Unity Console 已记录发送 `C2G_CreateRoomRequest`。
- Unity Console 已记录接收 `G2C_CreateRoomResponse`，其中 `ErrorCode=0`，并包含服务端生成的 `RoomId` 与 `PlayerId`。
- 服务端同时输出 `[Room] Created`，确认房间实体和房主 `RoomPlayer` 已创建并登记。

结论：
- “按钮点击 -> 客户端请求 -> 服务端 Handler -> 创建 Room/RoomPlayer -> 服务端响应 -> Unity 收到响应”完整链路已通过。
- 当前仍属于测试场景验证，尚未接入正式大厅 UI 或游戏 ECS 逻辑。

下一步：
- 只定义并导出加入房间协议，再实现加入房间服务端 Handler 和测试场景调用。

## 2026-08-21 - V1房间步骤3 - 加入房间协议与导出

目标：
- 在实现加入房间业务前，先让客户端和服务端拥有一致的加入请求与响应契约。

完成内容：
- 在 `Tools/NetworkProtocol/Outer/OuterMessage.proto` 定义 `C2G_JoinRoomRequest` 与 `G2C_JoinRoomResponse`。
- 请求只携带 `RoomId`；客户端不能声明自己的 `PlayerId`，服务端会根据当前 `Session` 创建新的 `RoomPlayer` 并分配身份。
- 响应返回服务端确认的 `RoomId`、加入者 `PlayerId`、房间名称、最大人数和当前人数。
- 运行协议导出器，已同步生成服务端与 Unity 客户端消息、opcode 和 `Session.C2G_JoinRoomRequest(roomId)` 强类型助手。

教学要点：
- 加入房间和创建房间一样使用 `IRequest/IResponse`，因为客户端需要知道加入是否成功以及服务器分配的 PlayerId。
- `RoomId` 是客户端请求目标，`PlayerId` 是服务器返回结果；把两者分开可以防止客户端伪造身份。
- 协议导出后 opcode 可能重新分配，因此客户端与服务端必须一起重新构建/启动，不能让新客户端连接旧协议 DLL。

验证：
- 导出器成功完成。
- 已检查客户端和服务端生成文件均包含加入请求、响应字段和相同 opcode。
- `dotnet build Server/Entity/Entity.csproj --no-restore` 通过，0 个警告、0 个错误。
- 加入 Handler 尚未实现；下一步先重建并重启服务端，再编写服务端加入逻辑。

## 2026-08-22 - V1房间步骤4 - 服务端加入房间 Handler

目标：
- 让第二个网络连接能够使用已有 `RoomId` 加入房间，并获得服务器分配的临时 `PlayerId`。

完成内容：
- `RoomErrorCode` 增加 `RoomNotFound` 和 `RoomFull`，将过期房间 ID 与人数已满定义为可预期业务失败。
- `RoomManagerComponentExtensions.TryJoinRoom` 按“重复入房 -> 房间存在 -> 人数未满 -> 创建成员 -> 写入索引”的顺序执行。
- 新增 `C2G_JoinRoomRequestHandler`：从当前 Session 查找 Gate Scene 的房间注册表，成功后创建 `RoomPlayer`，将其 ID 返回为 `PlayerId`，并返回当前成员数。
- 客户端传入的只有 `RoomId`；服务端不接受客户端声称的 PlayerId，也不允许一个 Session 同时属于多个房间。

教学要点：
- 失败检查必须发生在创建 `RoomPlayer` 之前，否则请求失败时可能留下“幽灵成员”。本实现只有所有检查通过后才修改房间和 Session 索引。
- `RoomManagerComponent` 缺失时返回 `RoomNotFound`，因为当前没有可供加入的服务端房间注册表；这属于业务失败而不是让 Handler 抛异常。
- 处理器仍使用普通 `MessageRPC`，加入房间目前只属于当前 Gate Scene，不需要 Address、Roaming 或多服务器路由。

验证：
- `dotnet build Server/Hotfix/Hotfix.csproj --no-restore` 通过，0 个警告、0 个错误。
- 尚未重建并重启实际 `Main` 进程，也尚未在 Unity 测试场景调用加入 RPC；这两项是下一步验收内容。

## 2026-08-22 - V1房间步骤4验证 - 第二个客户端加入房间

验证结果：
- Unity 测试脚本在第一个连接上创建 `Room1`，服务端输出：`[Room] Created: RoomId=887887113211871232, OwnerPlayerId=887887113211871233, MaxPlayers=2`。
- 第二个连接使用相同 `RoomId` 调用加入请求，服务端输出：`[Room] Joined: RoomId=887887113211871232, PlayerId=887887851946246144, CurrentPlayers=2/2`。
- 服务端确认成员数从 1 增加到 2，加入者获得了不同于房主的新 `PlayerId`，房间已达到 V1 双人上限。

当前结论：
- 已验证服务端创建房间、第二个 Session 加入、服务端生成第二个 `RoomPlayer` 和人数限制逻辑可行。
- 若要把“加入房间端到端验收”标记为完成，还需在 Unity Console 确认 `G2C_JoinRoomResponse` 的 `ErrorCode=0` 和返回的 `PlayerId`；服务端日志本身只证明请求已处理成功，不能单独证明客户端已读取响应。

ID 观察：
- `RoomId` 与 `OwnerPlayerId` 相差 1 是 Fantasy 默认 Entity ID 工厂的正常结果。创建房间时先创建 `Room`，紧接着创建房主 `RoomPlayer`，两次使用同一 Scene 的 ID 工厂，在相同时间片内使用连续的 sequence，因此数值相邻。
- 这个相邻关系不是业务规则，不能通过 `RoomId + 1` 推导房主或其他玩家 ID；后续任意实体创建都会消耗 sequence，玩家 ID 也可能因为时间片变化而与房间 ID 相差很大。

## 2026-08-22 - V1房间步骤4验收完成 - 加入房间 RPC 端到端通过

验证结果：
- 第二个 Unity 客户端使用第一个客户端创建的 `RoomId` 发起加入请求。
- Unity Console 收到 `G2C_JoinRoomResponse`，显示加入成功，响应 `ErrorCode=0`，并返回新的 `PlayerId`。
- 服务端输出 `[Room] Joined`，且 `CurrentPlayers=2/2`，与客户端响应的房间状态一致。

结论：
- “第二个客户端 -> 加入请求 -> 服务端查找房间 -> 创建第二个 RoomPlayer -> 返回 PlayerId -> Unity 收到响应”完整链路已通过。
- 创建房间与加入房间的基础业务验证完成；当前仍停留在测试场景，尚未接入正式大厅或游戏 ECS。

下一步：
- 定义并导出房间准备协议，随后实现服务端准备状态更新和测试场景调用。

## 2026-08-22 - V1房间步骤5 - 准备状态协议与导出

目标：
- 定义客户端通知服务端“准备/取消准备”的最小通信契约。

完成内容：
- 在 `Tools/NetworkProtocol/Outer/OuterMessage.proto` 定义 `C2G_ReadyMessage`，字段为 `IsReady`。
- 协议使用 `IMessage` 单向消息，因为客户端只需要发送状态变化，不需要为每次点击等待一个 RPC 响应。
- 运行协议导出器，已同步生成服务端与 Unity 客户端消息、opcode，以及 `session.C2G_ReadyMessage(bool isReady)` 强类型助手。

教学要点：
- `IMessage` 适合“通知服务器发生了一个状态变化”；`IRequest/IResponse` 适合“请求服务器处理并返回结果”。准备状态先采用通知，是因为状态最终会通过后续房间状态广播统一同步给客户端。
- 消息只携带 `IsReady`，没有 `PlayerId`。服务端会从接收消息的 `Session` 查找对应 `RoomPlayer`，避免客户端替别人修改准备状态。
- 生成代码仍然不能手工修改；以后改变准备协议必须修改 `.proto` 后重新运行导出器。

验证：
- Fantasy 协议导出器成功完成。
- 已检查 Unity 与服务端生成文件包含 `C2G_ReadyMessage`、`IsReady` 和相同 opcode。
- 当前尚未实现服务端准备 Handler，也尚未在测试场景发送准备消息；下一步完成服务端状态更新并验证日志。

## 2026-08-22 - V1房间步骤6 - 服务端准备状态 Handler

目标：
- 让服务端真正处理 `C2G_ReadyMessage`，把准备或取消准备写入当前连接对应的 `RoomPlayer`。

完成内容：
- 在 `RoomManagerComponentExtensions` 新增 `TrySetReady`，先通过 `SessionId -> RoomId` 索引找到房间，再确认房间成员中的 Session，最后更新该成员的 `IsReady`。
- 新增 `C2G_ReadyMessageHandler`，继承 Fantasy 的 `Message<C2G_ReadyMessage>`，处理单向准备消息。
- 服务端日志输出 `RoomId`、`PlayerId`、当前准备状态和已准备人数，便于测试场景验证。
- 未入房或房间索引无效的 Session 不会创建 `RoomManagerComponent`、Room 或 RoomPlayer，只记录 `Ready ignored` 警告。

教学要点：
- 客户端传来的 `IsReady` 只是请求值；服务端通过收到消息的 Session 决定修改哪个成员，因此客户端不能替别人准备。
- `IMessage` 没有 RPC 响应，本阶段用服务端日志验证；正式房间功能需要增加 `G2C_RoomStateMessage` 或类似广播，让所有客户端看到权威准备状态。
- 当前房间最多只有两名成员，遍历成员查找 Session 足够清晰；进入高频输入同步阶段时再考虑增加 `SessionId -> PlayerId` 的直接索引。

验证：
- `dotnet build Server/Hotfix/Hotfix.csproj --no-restore` 通过，0 个警告、0 个错误。
- 尚未重建并重启 `Main`，也尚未在 Unity 测试场景点击准备和取消准备；下一步进行端到端验证。

## 2026-08-22 - V1房间步骤6验收完成 - 服务端准备状态更新

验证结果：
- Unity 测试场景发送准备消息后，服务端输出：`[Room] Ready updated: RoomId=888046868815413248, PlayerId=888046868815413249, IsReady=True, ReadyPlayers=1`。
- 日志证明消息已到达 `C2G_ReadyMessageHandler`，服务端根据当前 Session 找到了正确的 `RoomPlayer`，并将 `IsReady` 更新为 `true`。
- 准备/取消准备按钮逻辑已完成测试；取消准备会发送 `IsReady=false` 并由同一个服务端 Handler 更新状态。

结论：
- “客户端准备消息 -> 服务端 Handler -> 当前成员状态更新”的链路已通过。
- 当前客户端还没有收到其他成员准备状态的权威通知；服务端日志只能验证服务器状态，下一步需要增加房间状态广播。

下一步：
- 定义并导出 `G2C_RoomStateMessage`，让房间内每个客户端都能看到成员数量、准备状态和房间阶段。

## 2026-08-22 - V1房间步骤7 - 房间状态广播协议与导出

目标：
- 定义服务端向房间内所有客户端发送权威成员状态的通信契约。

完成内容：
- 在 `Tools/NetworkProtocol/Outer/OuterMessage.proto` 定义 `G2C_RoomStateMessage`。
- 广播包含 `RoomId`、`RoomName`、`MaxPlayerCount`、`RoomState` 和 `Players` 列表。
- 定义 `RoomPlayerState`，只暴露 `PlayerId`、`IsReady` 和 `IsOwner`；不把 `Session`、Entity 引用或其他服务端对象发送给客户端。
- 当前 `RoomState` 约定：`0=等待玩家`、`1=准备完成`、`2=游戏中`、`3=已结束`。本阶段先使用前两个状态。
- 运行协议导出器，已同步生成客户端与服务端消息、opcode，以及 `Session.G2C_RoomStateMessage(...)` 强类型发送助手。

教学要点：
- 创建/加入/准备是客户端到服务端的请求或通知；`G2C_RoomStateMessage` 是服务端到客户端的主动推送，目的是让房间内所有客户端看到同一份权威状态。
- 广播消息中的玩家列表是“公开视图”，不是直接序列化 Fantasy Entity。客户端只需要 PlayerId、准备状态和房主标记，不能接触 Session 或服务端实体引用。
- `repeated RoomPlayerState Players` 会由导出器生成消息列表。服务端发送前需要为每个成员创建状态对象，消息发送完成后由 Fantasy 对象池负责回收。

验证：
- Fantasy 协议导出器成功完成。
- 已检查 Unity 与服务端生成文件包含 `G2C_RoomStateMessage`、`RoomPlayerState`、成员列表字段和相同 opcode。
- 当前尚未实现服务端广播，也尚未在 Unity 接收房间状态；下一步完成发送端。

## 2026-08-22 - V1房间步骤8 - 服务端广播房间状态

目标：
- 将服务端内存中的房间权威状态推送给房间内所有客户端，为下一步 Unity 房间面板显示做准备。

完成内容：
- 新增 `Server/Hotfix/Room/RoomStateBroadcastHelper`，统一构造并广播 `G2C_RoomStateMessage`。
- 广播内容包括房间 ID、名称、人数上限，以及每个成员的临时 `PlayerId`、准备状态和房主标记。
- 创建房间成功后立即广播一次，使房主可以获得完整的初始房间状态。
- 第二个客户端加入成功后广播一次，使房主和加入者都获得同一份成员列表。
- 准备或取消准备成功后广播一次，使所有成员都看到服务端确认后的准备状态。
- 每个 Session 使用独立的消息对象。Fantasy 的 `Session.Send` 会同步序列化并自动归还对象池，不能把同一个已发送对象重复交给多个连接。
- 服务端阶段值暂时按协议约定计算：`0` 表示当前仍在等待，`1` 表示当前房间内所有已加入成员都准备完成；不要求房间达到人数上限。游戏中和已结束状态留给后续流程。

教学要点：
- 房间状态广播不是客户端互相转发，而是服务端根据 `Room` 和 `RoomPlayer` 重新生成公开视图。这样每个客户端看到的都是同一份权威结果，客户端不能伪造其他玩家的准备状态。
- “公开视图”只包含协议明确需要的字段，不能把服务端 `Session`、Fantasy Entity 引用或内部字典直接放进网络消息。
- 对象池消息的生命周期由 Fantasy 的发送流程管理：消息在序列化后会被回收；广播多个连接时必须为每个连接创建独立实例。

验证：
- `dotnet build .\\ECSSurvioursServer\\Server\\Hotfix\\Hotfix.csproj --no-restore` 通过，0 个警告、0 个错误。
- 尚未在 Unity 中接收并显示 `G2C_RoomStateMessage`；下一步新增客户端消息 Handler，并在 `FantasyNetScripts/Room/RoomPanel` 中打印和保存服务端状态。

## 2026-08-22 - V1房间步骤9 - Unity 接收房间状态

目标：
- 让测试场景中的每个 Unity 客户端接收服务端广播，并能观察房间成员、准备状态和房间阶段。

完成内容：
- 新增 `Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs`，使用 Fantasy 的 `Message<G2C_RoomStateMessage>` 自动接收服务器主动推送。
- 处理器将网络消息转交给当前场景的 `RoomPanel`，没有在网络层直接保存 Unity ECS 或 UI 对象状态。
- `RoomPanel` 保存服务端确认的 `RoomId` 和当前客户端临时 `PlayerId`，并新增 `ApplyServerRoomState`。
- `ApplyServerRoomState` 根据服务端成员列表校正当前客户端的 `isReady`，同时在 Unity Console 输出成员 ID、房主标记、准备状态、准备人数和 `RoomState`。
- 创建和加入房间成功后保存服务端返回的 RoomId/PlayerId，避免继续使用输入框中的旧房间号或客户端猜测的身份。

教学要点：
- Fantasy 的 `Message<T>` 处理器是服务端主动消息在客户端的接收入口；客户端不需要轮询服务器，也不需要自己解析 opcode 或字节流。
- 客户端原先点击按钮时的 `isReady=true/false` 只能当作界面即时反馈，最终值必须以 `G2C_RoomStateMessage` 为准。这样当另一个客户端改变状态，或者服务器拒绝/修正状态时，本地不会长期显示错误结果。
- `RoomPanel` 只接收公开状态快照，仍然不会持有服务端 `Room`、`RoomPlayer` 或 `Session` 引用；网络对象与正式 ECS 逻辑的桥接会在后续步骤单独设计。

验证：
- 服务端 `Hotfix.csproj` 构建通过，0 个警告、0 个错误。
- Unity 项目脚本的独立 `dotnet build Assembly-CSharp.csproj --no-restore` 因 Unity 临时生成的 `project.assets.json` 不存在而无法作为有效验证；需在 Unity 编辑器重新编译。
- 下一步请启动最新服务端，在 `FantasyNetTestScene` 中用两个客户端验证：创建、加入和准备后，两个 Console 都出现 `[FantasyNetRoom] 收到房间状态`，且成员列表一致。

## 2026-08-22 - V1房间规则修正 - 未满员房间允许开始

修正内容：
- 房间是否可开始不再要求 `Members.Count == MaxPlayerCount`。
- 只要房间内已有成员，且所有当前成员的 `IsReady` 都为 `true`，就广播 `RoomState=1`。
- `MaxPlayerCount` 仍然只表示人数上限，继续用于拒绝超过容量的新成员。

原因：
- “最大人数”是容量限制，不是开始所需的最低人数。双人房间中一名玩家也可以先准备并进入可开始状态，后续开始按钮或正式游戏规则再决定是否允许房主真正启动对局。

## 2026-08-22 - V1房间步骤9验收完成 - 房间状态广播端到端通过

验证结果：
- Unity 测试场景收到服务端推送：`RoomId=888106122184228864`、`Players=2/2`、`ReadyPlayers=2`、`RoomState=1`。
- 成员列表包含两个不同的 `PlayerId`，并正确标记一名 `Owner=True` 和一名 `Owner=False`。
- 两个客户端均能收到服务端广播，说明创建、加入、准备状态变化和房间状态推送链路完整通过。

结论：
- 当前房间状态广播功能验收完成。
- `RoomState=1` 目前表示“当前已加入成员全部准备”，还没有真正切换到游戏场景；下一步设计并实现房主发起开始游戏请求。

## 2026-08-22 - V1房间步骤10 - 开始游戏协议与服务端校验

目标：
- 建立“房主请求开始游戏”的协议，并让服务端在状态切换前执行完整权限和准备校验。

协议设计：
- 新增 `C2G_StartRoomRequest // IRequest,G2C_StartRoomResponse`。
- 请求没有 `RoomId`、`PlayerId` 字段。客户端只表达“我要开始我当前所在的房间”，服务端根据当前 `Session` 反查身份和房间，避免客户端伪造其他玩家或房间。
- 新增 `G2C_StartRoomResponse // IResponse`，返回 `ErrorCode`、服务端确认的 `RoomId` 和切换后的 `RoomState`。
- 这里必须使用请求/响应，因为开始游戏有明确的成功或失败结果；准备状态则是单向通知，后续通过房间广播观察权威结果。

完成内容：
- 在 `Tools/NetworkProtocol/Outer/OuterMessage.proto` 定义开始游戏请求和响应。
- 运行协议导出器，客户端生成 `await session.C2G_StartRoomRequest()`，服务端和客户端 opcode 已同步。
- `Room` 新增服务端保存的状态字段：`0=等待`、`1=当前成员全部准备`、`2=游戏中`。
- 新增 `TryStartRoom`，依次检查当前 Session 是否在房间、是否为房主、是否已经开始、当前所有成员是否准备；全部通过后才把状态写为 `2`。
- 新增 `C2G_StartRoomRequestHandler`，失败写入可预期业务错误码，成功后广播 `RoomState=2`。
- 新增错误码：`NotInRoom`、`NotOwner`、`NotAllReady`、`AlreadyStarted`。
- 广播助手优先保留已开始状态，避免下一次广播根据准备状态把 `RoomState=2` 错算回 `1`。

教学要点：
- 协议字段不是越多越好。能由服务端上下文可靠推导的身份字段不应让客户端传入；少一个可伪造字段，就少一个校验入口。
- “房主”和“当前连接”是两个不同概念：服务器先用 Session 找到当前 RoomPlayer，再比较其 `Id` 与 `OwnerPlayerId`，而不是相信客户端传来的 `PlayerId`。
- 房间状态从“根据条件计算”变成“服务端实体保存的状态”后，才能表达不可逆的业务阶段，例如已经进入游戏，防止后续广播回退。

验证：
- `dotnet build .\\ECSSurvioursServer\\Server\\Hotfix\\Hotfix.csproj --no-restore` 通过，0 个警告、0 个错误。
- `Main` 整体构建被正在运行的服务端进程占用 DLL 阻止；停止旧服务端后需重新构建并启动 `Main`，再进行开始请求测试。
- Unity 客户端开始按钮尚未接入；下一步添加 `RoomPanel` 的开始调用，并分别测试房主成功、非房主拒绝、未全部准备拒绝和重复开始拒绝。

## 2026-08-22 - V1房间步骤10验收完成 - 开始游戏请求通过

验证结果：
- 房间创建和加入成功，房间内有两名成员。
- 非房主发起开始请求，服务端返回 `ErrorCode=10007`，正确拒绝。
- 房主在仍有成员未准备时发起开始请求，服务端返回 `ErrorCode=10008`，正确拒绝。
- 两名成员都准备后，房主发起开始请求，服务端输出 `[Room] Started`，房间状态切换为 `State=2`。
- Unity `RoomPanel` 已通过生成的 `session.C2G_StartRoomRequest()` 发起请求，并在客户端读取 `ErrorCode` 和 `RoomState`。

客户端代码修正：
- `G2C_StartRoomResponse` 使用 `using` 及时归还 Fantasy 对象池。
- 只有 `ErrorCode=0` 才打印开始成功；服务端拒绝会作为警告显示，避免把失败误认为状态切换成功。

教学要点：
- 业务错误码不是异常。非房主和未准备属于正常的业务拒绝，客户端应该读取 `ErrorCode` 后显示合适反馈，而不是依赖异常捕获。
- RPC 响应也是 Fantasy 的对象池消息；客户端使用 `using var response` 表示“使用完即归还”，这和 `Call` 的网络等待逻辑是两件事。
- `RoomState=2` 目前只完成房间状态转换，还没有加载 `GameScene` 或创建网络玩家；下一阶段才把这个状态连接到正式游戏流程。

下一步：
- 设计开始成功后的客户端动作：所有客户端收到 `RoomState=2` 后，进入正式游戏场景，并保留房间/玩家身份供后续 ECS 网络同步使用。

## 2026-08-22 - V1房间步骤11 - 开始后进入 GameScene 的客户端入口

目标：
- 在服务端确认房间进入 `RoomState=2` 后，让所有客户端进入正式 `GameScene`，并让网络连接和临时玩家身份跨场景保留。

完成内容：
- `FantasyNetworkManager` 现在使用 `DontDestroyOnLoad` 跨场景保留，避免测试场景销毁时触发 Fantasy Runtime 和 Session 断开。
- 网络管理器增加重复实例保护，重新加载测试场景时不会留下多个连接管理器。
- `AfterSceneLoad` 初始化逻辑增加连接状态判断；已有连接时不重置、不重复连接，避免进入 `GameScene` 后重新建立 Session。
- `FantasyNetworkManager` 持久化保存服务端确认的 `CurrentRoomId`、`CurrentPlayerId` 和 `CurrentRoomState`。
- `RoomPanel` 在创建/加入成功后把服务端返回的 RoomId/PlayerId 写入持久化网络管理器。
- `RoomPanel.ApplyServerRoomState` 收到 `RoomState=2` 后，调用项目已有的 `YooAssetManager.LoadSceneAsync("Scene", "GameScene")`。
- 加载入口带有单次加载标记，避免同一客户端因为重复广播同时发起多个场景加载请求。

教学要点：
- 场景对象和网络连接是两种不同生命周期。`RoomPanel` 可以随大厅场景销毁，但 `Session` 必须继续存在，所以网络管理器要放到跨场景对象上。
- 服务端广播是所有客户端切换场景的共同触发信号；客户端不应该由房主本地强制切场景，否则其他客户端可能还没有收到服务端确认。
- `AfterSceneLoad` 不等于“只在游戏启动时执行”，它会在后续场景加载时再次触发。因此跨场景网络对象必须判断当前连接状态，不能每次场景加载都重置 Runtime。
- 这一步只负责把客户端带入正式场景，不代表网络玩家实体已经生成；Session/PlayerId 保留后，下一步才将它们交给 ECS 玩家生成系统。

验证状态：
- 服务端开始请求和房间状态切换已经端到端通过。
- 场景切换入口已写入客户端，但尚未在 Unity Play Mode 验证场景加载、心跳持续和两个客户端同时进入 `GameScene`。
- 下一步先做一次双客户端场景切换验收，确认无断线和重复连接，再设计网络玩家 ECS 身份组件。

## 2026-08-22 - V1网络管理器重构 - 单例与跨场景生命周期

改动：
- `FantasyNetworkManager` 改为标准单例，使用 `FantasyNetworkManager.Instance` 提供唯一全局访问入口。
- 单例对象通过 `DontDestroyOnLoad` 跨场景持有 Fantasy `Session`。
- 重复网络管理器只销毁自身；只有真正的单例对象销毁时才清理 `Runtime`，避免重复对象误断开现有连接。
- `AfterSceneLoad` 会重新登记持久化对象并避免进入 `GameScene` 后重复连接。
- 增加很小的 Play Mode 重置标记，处理关闭 Domain Reload 时静态单例引用被清空、但持久化场景对象仍然存在的情况。
- `RoomPanel` 和 `FantasyNetworkEcsBridge` 优先使用单例作为网络管理器来源，Inspector 引用仍可作为明确覆盖。

为什么单例和 `DontDestroyOnLoad` 要同时存在：
- 单例只解决“整个客户端只有一个管理器、其他模块如何访问”；它本身不会阻止对象随场景销毁。
- `DontDestroyOnLoad` 只解决“对象跨场景存活”；它本身不会阻止新场景再创建第二个管理器。
- 两者结合后，`FantasyNetworkManager` 才能在大厅和 `GameScene` 之间保持唯一，并继续持有同一个 Session。

验证状态：
- 已完成代码级检查，服务端逻辑不受影响。
- 尚未在 Unity Play Mode 验证关闭/开启 Domain Reload 下的重复场景加载、Session 和心跳持续；该项仍需实测。

## 2026-08-22 - V1客户端场景管理 - 抽离 MyScenenManager

目标：
- 将房间模块中的场景加载细节抽离到独立的场景管理器，让 `RoomPanel` 只表达“进入游戏场景”的业务意图。

完成内容：
- 新增 `Assets/Scripts/FantasyNetScripts/Scene/MyScenenManager.cs`。
- `MyScenenManager` 使用单例和 `DontDestroyOnLoad`，整个客户端只保留一个场景加载管理器。
- 管理器内部统一保存 YooAsset 的 `Scene` 包名和 `GameScene` 地址，`RoomPanel` 不再定义这些常量。
- 管理器内部等待 `AssetLauncher.IsReady` 或 `AssetLauncher.IsFailed`，并统一输出加载成功、失败和异常日志。
- 管理器使用加载标记拦截重复请求；房间广播重复到达时不会同时加载多个 `GameScene`。
- `RoomPanel` 收到 `RoomState=2` 后只调用：`MyScenenManager.GetOrCreate().LoadGameSceneAsync()`。

教学要点：
- `RoomPanel` 的职责是处理房间协议和房间状态；YooAsset 包名、资源初始化等待和场景地址属于场景基础设施，不应散落在房间业务脚本中。
- 管理器暴露 `LoadGameSceneAsync` 这样的业务入口，同时保留通用 `LoadSceneAsync(address)`，这样调用方不需要知道底层使用的是 YooAsset 还是其他加载方案。
- 重复加载保护应放在管理器内部。调用方只负责发起意图，不需要每个面板都自己维护 `isLoading`，避免不同模块各写一套不一致的防重复逻辑。

验证状态：
- 已完成代码检查，`RoomPanel` 已移除场景包名、场景地址和加载状态字段。
- 尚未在 Unity Play Mode 验证通过房间状态广播进入 `GameScene`；下一步继续做双客户端场景切换和心跳保持验收。

## 2026-08-22 - V1客户端场景管理 - MainScene 开始按钮统一入口

改动：
- `MainMenuStartButton` 移除 `scenePackageName` 和 `gameSceneAddress` 字段。
- 移除按钮脚本中直接等待 `AssetLauncher` 和调用 `YooAssetManager.LoadSceneAsync` 的实现。
- 主界面开始按钮现在调用 `MyScenenManager.GetOrCreate().LoadGameSceneAsync()`。
- `MainMenuStartButton` 只保留按钮禁用、加载完成/失败后的恢复逻辑；场景配置和资源加载职责统一归属 `MyScenenManager`。

教学要点：
- 场景加载管理器统一后，房间面板和主界面使用同一个入口，后续修改资源包名、场景地址或加载框架时只需要修改一个地方。
- UI 脚本仍然可以保留自己的交互状态，例如禁用按钮防止重复点击，但不应该复制场景加载器内部的 `AssetLauncher`、YooAsset 和地址配置。
- `MainPanel` 是场景中的 GameObject 名称，实际挂载的脚本是 `MainMenuStartButton`；排查功能时要区分对象名和脚本类名。

验证状态：
- 已完成代码级拆分，主界面和房间面板均通过 `MyScenenManager` 进入 `GameScene`。
- Unity Play Mode 场景加载仍需后续统一验收。

## 2026-08-22 - V1大厅 UI 接入 UIManager - RoomPanel 迁移到 MainScene

目标：
- 将已在测试场景验证通过的房间面板接入正式 `MainScene`。
- 让 `GlobalCanvas`、`MainPanel` 和动态 `RoomPanel` 遵循同一套 UI 生命周期。

完成内容：
- `UiPanelId` 新增 `MainMenu` 和 `Room`，分别表示主菜单面板和多人房间面板。
- `UIManager` 将 `GlobalCanvas` 作为持久化 UI 根节点，并把其下预置的 `MainPanel` 注册到面板缓存。
- `UIManager` 增加 `RoomPanel` 的 YooAsset 地址映射，首次点击双人按钮时加载并实例化，后续只切换激活状态。
- `MainPanel` 的单人按钮继续通过 `MyScenenManager` 进入 `GameScene`；双人按钮改为隐藏主菜单并调用 `UIManager.ShowPanel(UiPanelId.Room)`。
- 收到服务端 `RoomState=2` 时，客户端先隐藏房间/主菜单面板，再由 `MyScenenManager` 加载 `GameScene`。
- `UIManager.OnSceneLoaded` 在进入 `GameScene` 后再次隐藏持久化大厅 UI；返回 `MainScene` 时显示主菜单并隐藏房间面板。
- `GlobalCanvas` 修正旧场景序列化的零缩放，避免其下所有 UI 在运行时不可见。
- 清理 `MainScene` 中重复挂载在 `BtDuoRenStart` 上的 `MainPanel` 组件，避免双人按钮重复响应。
- `RoomPanel` 增加房间 ID 输入框自动读取和创建成功后的回填，并补齐网络方法注释。

教学要点：
- 持久化 UI 根节点和动态面板是两个层次：`GlobalCanvas` 负责跨场景存活，`UIManager` 负责面板缓存和显示状态，具体面板负责业务请求。
- `MainPanel` 已经存在于 `MainScene`，所以只注册进 UIManager 缓存，不需要为了统一管理而复制一份预制体；`RoomPanel` 是低频面板，适合按需从 `UIPrefab` 加载。
- 进入对局时不能只依赖场景销毁来清理大厅 UI，因为 `GlobalCanvas` 会跨场景保留；因此需要在场景加载事件和房间状态切换两个位置都明确隐藏。
- 房间状态消息仍由网络 Handler 转交给 `RoomPanel`，UIManager 只负责生命周期，不参与协议解析或服务端权威判断。

验证状态：
- 已完成代码和场景 YAML 检查，确认 `MainScene` 已包含 `FantasyNetworkManager`、`FantasyNetworkEcsBridge`、`UIManager`、`GlobalCanvas` 和唯一 `MainPanel`。
- 尚未在 Unity Play Mode 验证双人按钮打开房间面板、两个客户端房间操作以及进入 `GameScene` 后大厅 UI 隐藏；下一步进行该条端到端验收。

## 2026-08-22 - V1大厅 UI 接入验收通过

验证结果：
- Unity 从 `MainScene` 启动后，双人按钮可以正常打开由 `UIManager` 管理的 `RoomPanel`。
- `RoomPanel` 可以正常完成创建房间、加入房间、准备和开始请求。
- 两个客户端收到服务端 `RoomState=2` 后都进入 `GameScene`。
- 进入 `GameScene` 后 `MainPanel` 和 `RoomPanel` 均正确隐藏，没有残留大厅 UI。
- `FantasyNetworkManager`、Session 和心跳在场景切换后保持正常，没有重复连接或重复管理器。
- `GlobalCanvas` 下的动态面板可以正常加载、显示和缓存复用。

阶段结论：
- 测试场景中的房间联机流程已经成功接入正式主界面入口。
- `FantasyNetTestScene` 继续保留为独立网络回归测试场景，不参与正式大厅流程。
- 下一步进入网络玩家身份与 ECS 玩家实体桥接：先同步服务端分配的 `PlayerId`，再设计本地玩家和远端玩家的身份组件。

## 2026-08-22 - V1网络身份进入 ECS - NetworkPlayerIdentity 桥接

目标：
- 将服务端已经确认的临时 `RoomId/PlayerId` 复制到 Unity ECS，给后续本地玩家和远端玩家实体绑定身份准备数据入口。

数据流：
```text
服务端创建/加入房间响应
        -> RoomPanel 保存 RoomId/PlayerId
        -> FantasyNetworkManager.CurrentRoomId/CurrentPlayerId
        -> FantasyNetworkEcsBridge.Update()
        -> ECS 单例 NetworkPlayerIdentity
```

完成内容：
- 新增 `NetworkPlayerIdentity : IComponentData`，保存 `RoomId`、`PlayerId` 和 `IsValid`。
- `FantasyNetworkEcsBridge` 在默认 ECS World 中创建并持续更新身份单例。
- 身份变化时输出 `[FantasyNetEcs] ECS 网络身份已更新`，便于在 Unity Console 验证数据是否已经流入 ECS。
- 关闭连接或连接失败时清空 `FantasyNetworkManager` 的房间/玩家身份，Bridge 会把 ECS 身份同步为无效，避免继续使用过期身份。
- Bridge 在 ECS World 重建和自身销毁时清理身份实体，兼容场景切换及关闭/开启 Domain Reload 的 Play Mode。

教学要点：
- `FantasyNetworkManager` 仍然是唯一可以接触 Fantasy `Session` 的对象；ECS 只接收纯数据快照，不接收 Session、Entity 或其他托管网络对象。
- `PlayerId` 是服务端分配的网络身份，不等于 Unity ECS 的 `Entity`。前者用于网络协议和服务端成员识别，后者是客户端本地运行时对象；后续需要显式建立二者的映射。
- 当前组件是“客户端连接的身份单例”，不是玩家实体组件。这样先验证数据流，再把身份写入本地玩家实体，能把网络问题和实体生成问题分开定位。
- `IsValid=false` 是有意义的状态：客户端刚连接但尚未入房、离开房间或断线时，都不应该被当成一个可同步的网络玩家。

验证状态：
- `Assembly-CSharp.csproj` 编译通过，新增代码 0 个错误；项目原有 UniTask 分析器警告仍存在。
- 尚未在 Unity Play Mode 观察 `NetworkPlayerIdentity` 的日志变化；下一步启动服务端，进入 MainScene 后创建/加入房间，确认日志从 `Valid=False` 变为 `Valid=True`，再断开确认清零。

## 2026-08-22 - V1身份命名整理 - PlayerId 改为 RoomPlayerId

目标：
- 明确当前身份只是房间内临时成员身份，避免与未来账号系统的全局 `AccountId` 混淆。

完成内容：
- 修改协议源 `OuterMessage.proto`：创建响应、加入响应和房间状态广播中的 `PlayerId` 统一改为 `RoomPlayerId`，字段编号保持不变。
- 重新运行 Fantasy 协议导出器，更新服务端和 Unity 客户端生成代码；生成文件未手工修改。
- 服务端房间模型将 `OwnerPlayerId` 改为 `OwnerRoomPlayerId`，所有权限判断、响应和广播都使用新名称。
- `FantasyNetworkManager.CurrentPlayerId` 改为 `CurrentRoomPlayerId`。
- Unity `RoomPanel`、`NetworkPlayerIdentity`、ECS Bridge 的字段、日志和注释同步改为 `RoomPlayerId`。
- 服务端日志从 `PlayerId` 改为 `RoomPlayerId`，使排查日志直接表达“房间成员身份”。

命名约定：
```text
AccountId       未来账号系统分配的全局永久身份
RoomPlayerId    当前房间内的临时成员身份
Session         当前网络连接
Fantasy Entity.Id 服务端实体技术编号；V1 暂时复用为 RoomPlayerId 的来源
```

教学要点：
- 这次只改字段名称，不改协议字段编号，因此序列化布局保持不变；但客户端和服务端生成代码必须同时更新，不能只改一端。
- `RoomPlayerId` 仍不是永久账号身份。以后登录系统加入 `AccountId` 后，房间成员实体可以同时保存两者。

验证状态：
- Fantasy 协议导出器执行成功。
- Unity `Assembly-CSharp.csproj` 构建通过，0 个警告、0 个错误。
- 服务端 `Entity.csproj` 和 `Hotfix.csproj` 构建通过，0 个警告、0 个错误。
- 需要停止旧服务端并重新启动新构建的 `Main`，再用 Unity 验证创建、加入、房间广播和 ECS 身份日志。

## 2026-08-22 - V1身份设计决策 - 房主身份不直接替换为 OwnerAccountId

结论：
- 未来账号系统接入后，不把 `OwnerRoomPlayerId` 简单改名为 `OwnerAccountId`，而是同时保留两种身份。

字段职责：
```text
OwnerAccountId       房间长期归属者，来自登录后的全局账号身份
OwnerRoomPlayerId    当前房间成员列表中对应房主的临时成员身份
RoomPlayerId         当前客户端在本房间中的临时成员身份
```

原因：
- `OwnerAccountId` 适合处理房主重连、重新创建 `RoomPlayer` 或跨 Session 恢复房主权限，因为账号身份不会随连接变化。
- `OwnerRoomPlayerId` 适合当前房间内快速定位房主成员实体，以及向客户端映射当前成员列表中的房主对象。
- 如果只保留 `OwnerAccountId`，当前房间仍需要遍历成员才能找到对应的 `RoomPlayer`；如果只保留 `OwnerRoomPlayerId`，房主断线重连后新成员对象的 ID 变化，原房主身份无法自然恢复。

未来登录后的推荐模型：
```text
Room.OwnerAccountId       = 创建房间时服务端确认的账号 ID
Room.OwnerRoomPlayerId    = 当前房主 RoomPlayer 实体的运行时 ID
RoomPlayer.AccountId      = 当前成员绑定的账号 ID
RoomPlayer.Entity.Id      = 当前服务端实体编号，V1 暂时作为 RoomPlayerId 来源
```

权限判断原则：
- 客户端不提交 `AccountId`、`OwnerAccountId` 或 `RoomPlayerId` 来声明权限。
- 服务端从当前 `Session` 找到 `RoomPlayer`，再使用服务端保存的账号身份和房间归属进行判断。
- 房间广播继续只发送 `IsOwner`，不直接暴露账号 ID，避免把账号身份当作 UI 必需数据。

当前阶段：
- V1 尚无账号登录系统，因此继续使用 `OwnerRoomPlayerId` 是正确且足够的实现。
- 账号系统完成后，再增加 `AccountId` 字段并实现房主重连/转移策略；届时再决定何时更新 `OwnerRoomPlayerId`。

## 2026-08-22 - V1网络身份绑定到本地玩家 ECS 实体

目标：
- 将已经进入 ECS 单例的 `RoomId/RoomPlayerId` 继续绑定到 `GameScene` 中运行时生成的本地玩家实体。
- 保持 Fantasy 网络对象与高频 ECS 玩法逻辑隔离，先完成身份映射，不提前实现远端玩家同步。

完成内容：
- 新增 `NetworkRoomPlayer : IComponentData`，保存本地玩家实体对应的 `RoomId`、`RoomPlayerId` 和 `IsValid`。
- 新增 `NetworkPlayerIdentityBindingSystem`，查询 `LocalPlayerTag`，把 `NetworkPlayerIdentity` 单例复制到本地玩家实体。
- 本地玩家实体首次出现时由绑定系统添加 `NetworkRoomPlayer`；之后每帧更新身份快照。
- 断线、离开房间或尚未入房时，网络桥接会提供无效身份，绑定系统同步 `IsValid=false`，避免玩家实体继续使用过期网络身份。

数据流：
```text
Fantasy Session/房间响应
        -> FantasyNetworkManager
        -> FantasyNetworkEcsBridge
        -> NetworkPlayerIdentity ECS 单例
        -> NetworkPlayerIdentityBindingSystem
        -> LocalPlayerTag 玩家实体上的 NetworkRoomPlayer
```

教学要点：
- `NetworkPlayerIdentity` 是网络层到 ECS 的全局数据入口；`NetworkRoomPlayer` 是具体玩家实体上的映射结果，两者不是同一个用途。
- 绑定系统只复制数值，不把 Fantasy `Session`、服务端 `Entity` 或托管对象放进 ECS 组件，因此后续 Burst/Job 仍可安全读取组件。
- 现在只绑定本地玩家。远端玩家需要服务端广播成员/生成信息后再创建带 `RemotePlayerTag` 的实体，不能把本地单例直接当成所有玩家。

验证状态：
- 已完成代码和文档实现。
- Unity Play Mode 验证通过：进入房间后本地玩家实体日志显示 `IsValid=true`，并包含服务端确认的非零 `RoomId/RoomPlayerId`。
- 断开连接后验证通过：本地玩家实体日志显示 `IsValid=false`，`RoomId=0`、`RoomPlayerId=0`，旧身份没有继续残留。

阶段结论：
- 当前客户端已经能把“本次房间中的本地成员身份”绑定到本地 ECS 玩家实体。
- 下一步设计远端房间成员实体：其他客户端对应 `RemotePlayerTag` 和各自的 `NetworkRoomPlayer`，暂不接入账号系统和正式输入同步。

## 2026-08-22 - V1进入游戏成员快照 - 复用房间状态广播

目标：
- 为后续本地/远端玩家实体生成保留进入游戏时的权威成员列表。
- 不新增重复协议，也不把 Fantasy 对象池消息或 `Session` 引用保存到跨场景对象。

完成内容：
- 复用已有 `G2C_RoomStateMessage` 的 `Players` 列表；服务端在房间进入 `RoomState=2` 时已经向所有成员广播该列表。
- 新增 `NetworkRoomMemberSnapshot`，只保存 `RoomPlayerId`、`IsReady` 和 `IsOwner` 三个纯数据字段。
- `FantasyNetworkManager` 新增 `CurrentRoomMembers`，在收到房间状态后复制成员数据并跨场景保留。
- 连接失败、断线、重新进入 Play Mode 或切换到新房间时清空旧成员快照，避免旧玩家残留。
- `RoomPanel` 在处理广播时先将成员列表复制到网络管理器，之后消息对象仍可由 Fantasy 对象池正常回收。

教学要点：
- `G2C_RoomStateMessage` 是一次性网络消息；`CurrentRoomMembers` 是客户端自己的长期快照，两者生命周期不同。
- 只保存必要的公开数据，不保存 `Session`、服务端 `RoomPlayer` 或生成消息对象，避免跨场景引用失效对象。
- 现在只完成“成员名单可跨场景取得”，还没有根据名单生成远端实体；下一步会先让客户端区分本地成员与远端成员，再创建 `RemotePlayerTag` 实体。

验证状态：
- 已完成代码实现和客户端工程构建检查。
- 尚未在 Unity Play Mode 观察进入 `GameScene` 后快照中的成员数量；下一步先验证 `CurrentRoomMembers` 包含本地和远端成员的 `RoomPlayerId`，再进行 ECS 远端实体生成。

## 2026-08-23 - V1房间成员快照进入 ECS - 区分本地与远端成员

目标：
- 将网络管理器保存的 `CurrentRoomMembers` 复制到 ECS，让玩法系统可以读取当前房间的全部成员。
- 先完成本地/远端分类，不在这一小步创建远端玩家实体。

完成内容：
- 新增 `NetworkRoomMembersState : IComponentData`，保存成员快照所属的 `RoomId`、成员数量和有效状态。
- 新增 `NetworkRoomMember : IBufferElementData`，作为 ECS DynamicBuffer 元素保存 `RoomPlayerId`、准备状态、房主标记和客户端推导的 `IsLocal`。
- `FantasyNetworkEcsBridge` 创建房间成员状态实体及 DynamicBuffer，并持续复制 `CurrentRoomMembers`。
- `IsLocal` 通过“成员 `RoomPlayerId` 是否等于当前客户端 `CurrentRoomPlayerId`”计算；不依赖成员列表顺序，也不接受客户端输入的本地标记。
- 只有成员快照变化时才输出 `[FantasyNetEcs] ECS 房间成员已更新`，避免每帧刷屏。

教学要点：
- ECS 组件适合固定字段，成员数量可变的房间列表适合 DynamicBuffer；它们都只保存数值，不保存 Fantasy `Session` 或对象池消息。
- `IsLocal` 是客户端视角的分类结果：同一个服务端成员在不同客户端上可能分别被看作 Local 或 Remote，这是正常的。
- “成员列表中的 Remote”还不是“已经存在的远端玩家实体”；下一步才会根据这些元素创建带 `RemotePlayerTag` 的玩家实体。

验证状态：
- 已完成客户端代码和文档实现。
- 尚未在 Unity Play Mode 验证 ECS 日志是否出现一个 `Local` 和一个 `Remote` 成员；下一步启动双客户端进入 `GameScene`，检查成员数量和身份分类。

## 2026-08-23 - V1网络架构可视化文档

目标：
- 将当前已经实现的 Fantasy 网络部分以可交互 HTML 形式整理，帮助理解从 KCP 连接到 ECS 身份绑定的完整数据流。

完成内容：
- 新增 `Doc/NetworkArchitecture.html`。
- 页面按步骤展示连接、协议生成、创建/加入房间、状态广播、准备开始、场景切换、成员快照和 ECS 身份绑定。
- 每个流程步骤都附有对应项目文件、职责说明、设计原因和关键代码片段。
- 页面另外整理客户端层、协议层、服务端房间层、场景/UI 层、ECS 层以及尚未实现的远端实体/输入同步/账号系统边界。
- 根据学习需要继续细化页面：新增从 Unity 生命周期、`Runtime.Connect`、生成 RPC 助手、服务端 Handler、广播 Handler、房间快照、场景加载到 ECS `Entity`/`DynamicBuffer` 的 8 段逐行执行追踪。
- 每段追踪同时列出调用关系、输入输出、代码片段和逐行职责说明，明确网络身份最终如何写入 `LocalPlayerTag` 玩家实体。
- 针对快照理解继续增加“快照实验室”：用两名示例成员展示 `G2C_RoomStateMessage`、`CurrentRoomMembers`、ECS `DynamicBuffer<NetworkRoomMember>` 和玩家实体 `NetworkRoomPlayer` 的逐阶段数据形态。
- 页面明确说明四个阶段的数据归属和生命周期：Fantasy 对象池消息、跨场景 C# 快照、ECS 房间成员实体、真正的本地玩家 ECS 实体。
- 页面补充了每个阶段的实际代码、执行结果、清理时机，以及为什么不能跳过中间的纯数据复制。

验证：
- HTML 结构包含完整文档、8 个可点击流程节点和代码展示区域。
- 内嵌 JavaScript 语法检查通过。
- 详细版页面包含 8 个可展开执行步骤和 9 个代码块，HTML 结构与 JavaScript 语法检查通过。
- 快照实验室包含 4 个可点击阶段，能够分别查看网络消息、C# 快照、DynamicBuffer 和本地玩家实体的输入/输出。
- 该文档只用于学习和架构查看，不改变游戏运行逻辑。

## 2026-08-24 - V1根据成员快照生成远端 ECS 玩家实体

目标：
- 把 `NetworkRoomMembersState` 的远端成员从“名单数据”推进为真正存在于 Unity ECS World 中的远端玩家实体。
- 保持现有单机玩法系统仍只看到一个带 `PlayerTag` 的本地玩家。

完成内容：
- 修改 `PlayerSpawnSystem`：本地玩家生成后不再删除 `PlayerSpawnRequest` 和 `PrefabLoadResult`，以便远端系统继续复用已加载的 ECS 玩家预制体。
- 新增 `Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs`。
- 系统读取房间成员 DynamicBuffer，跳过 `IsLocal=true` 和无效 `RoomPlayerId`，为每个远端成员实例化 `Player.prefab` 的 ECS 根实体。
- 远端根实体移除 `PlayerTag`，添加 `RemotePlayerTag` 和 `NetworkRoomPlayer`，并把服务端确认的 `RoomId/RoomPlayerId` 写入身份组件。
- 远端测试出生点暂时使用本地出生点右侧每个 2 米的偏移，便于在 Hierarchy/Entities 调试中区分两个实体；这不是最终的出生点同步方案。
- 系统按 `RoomPlayerId` 去重，并在成员快照不再包含该 ID、房间身份失效或断线时清理远端实体及其 `LinkedEntityGroup`。
- `PlayerSpawnSystem.DestroyRuntimePlayers` 现在同时收集 `PlayerTag + LocalPlayerTag` 和 `RemotePlayerTag` 根实体，重新开始对局时统一清理。
- `Doc/NetworkArchitecture.html` 新增“生成远端 ECS 玩家”流程节点和快照实验室第五阶段。

设计解释：
- `NetworkRoomMember` 是房间名单中的一行纯数据；它本身不是玩家实体。
- `NetworkRemotePlayerSpawnSystem` 才负责把这行数据变成可渲染、可被后续同步系统读取的 ECS 实体。
- 本地实体使用 `PlayerTag + LocalPlayerTag`，远端实体使用 `RemotePlayerTag`。这是因为当前输入、敌人波次、相机和 UI 仍通过 `PlayerTag` 单例查询本地玩家；远端若保留 `PlayerTag` 会导致“多个本地玩家”并破坏既有系统。
- 当前不把 `Session`、服务端 `Entity` 或对象池消息写入 ECS。远端实体只保存可复制的数值身份，后续网络同步系统再读取这些组件。

验证：
- 已用临时收录新脚本的 `Assembly-CSharp.csproj` 完成一次 C# 工程构建，0 警告、0 错误；自动工程文件中的临时条目已移除。
- `Doc/NetworkArchitecture.html` 内嵌 JavaScript 语法检查通过。
- 尚未进行 Unity 双客户端 Play Mode 验证；下一步需要观察一个 `LocalPlayerTag`、一个 `RemotePlayerTag`、两个不同位置，以及远端成员离开后的清理日志。

阶段结论：
- V1 已从“能看到房间成员名单”推进到“能创建远端 ECS 玩家实体”。
- 下一阶段再设计远端位置快照和服务端权威移动，不在本阶段把输入同步、预测和战斗逻辑混进实体生成系统。

## 2026-08-24 - V1位置同步协议与服务端状态准备

目标：
- 为“客户端预测 + 服务端权威 + 远端快照”的位置同步建立第一层通信契约。
- 不改变当前本地 ECS 移动逻辑，先把消息字段和服务端状态容器确定下来。

完成内容：
- 在 `ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto` 新增 `C2G_PlayerInputMessage`。
- 输入消息只包含 `MoveX`、`MoveZ` 和客户端递增的 `InputTick`。它不包含 `RoomPlayerId`，因为服务端必须从收到消息的 `Session` 反查操作者；它也不包含最终位置，因为位置应由服务端计算。
- 新增 `G2C_PlayerSnapshotMessage` 和 `PlayerPositionState`，包含 `RoomId`、`ServerTick`、`RoomPlayerId`、服务端位置和 `LastProcessedInputTick`。
- 运行 `Fantasy.ProtocolExportTool.dll export --silent`，更新客户端和服务端的 `OuterMessage.cs`、`OuterOpcode.cs`、`NetworkProtocolHelper.cs` 等生成文件。
- 为服务端 `RoomPlayer` 增加 `PositionX/PositionY/PositionZ` 和 `LastProcessedInputTick`，为下一阶段权威模拟保存状态。

为什么先做协议：
- `.proto` 是两端通信的唯一契约。先固定字段含义，可以避免客户端、服务端各自猜测“位置”和“输入序号”的意义。
- 输入意图和最终位置必须分开：输入是客户端请求，位置是服务端权威结果。
- `InputTick` 不是时间，它是客户端给每次输入的序号。服务端在快照中返回最后处理到的序号，客户端未来可以删除已确认输入并重放未确认输入。

当前尚未实现：
- 服务端固定 Tick 尚未读取 `RoomPlayer.InputMoveX/InputMoveZ` 并修改位置；当前 Handler 只读取、验证和保存输入意图。
- 服务端尚未开始固定 Tick 模拟和广播 `G2C_PlayerSnapshotMessage`。
- Unity 尚未接收位置快照，也尚未实现本地预测缓存、回滚和重放。

验证：
- 服务端 `Entity` 构建通过，0 警告、0 错误。
- 服务端 `Hotfix` 构建通过，0 警告、0 错误。
- Unity `Assembly-CSharp` 构建通过，0 错误；保留项目原有 UniTask 签名警告。

阶段结论：
- 当前客户端仍然按原有 `PlayerInputSystem -> CharacterMoveDirection -> CharacterMoveSystem` 本地移动。
- 新协议只是为下一阶段服务端模拟准备，尚未改变游戏行为。

## 2026-08-24 - V1服务端接收移动输入意图

目标：
- 让服务端真正接收客户端的移动输入，并把输入绑定到服务端根据 `Session` 找到的 `RoomPlayer`。
- 保持网络消息处理和位置模拟分离，避免每个网络包直接改变游戏世界。

完成内容：
- 新增 `ECSSurvioursServer/Server/Hotfix/PlayerInput/C2G_PlayerInputMessageHandler.cs`。
- 新增 `RoomManagerComponentExtensions.TryGetRoomPlayer`，统一通过 `SessionId -> RoomId -> RoomPlayer` 查找操作者。
- Handler 拒绝不在房间、房间尚未开始、非有限浮点数和超出规则的输入。
- 输入方向限制在单位圆内，避免同时按两个方向时出现对角线速度变快。
- 通过 `InputTick` 丢弃重复或乱序输入；服务端不接受客户端提交的 `RoomPlayerId` 或最终坐标。
- `RoomPlayer` 新增 `InputMoveX/InputMoveZ` 和 `LastReceivedInputTick`。`LastReceivedInputTick` 表示网络层已收到的输入；`LastProcessedInputTick` 仍保留给后续固定 Tick 模拟确认使用。
- 首次收到有效输入时输出一条服务端日志，避免每个输入包刷屏。

逐条执行：
```text
C2G_PlayerInputMessage
    -> MessageHandler.Run(Session, message)
    -> RoomManagerComponentExtensions.TryGetRoomPlayer
    -> 校验 Room.State == PlayingState
    -> 归一化 MoveX/MoveZ
    -> 丢弃旧 InputTick
    -> 保存 RoomPlayer.InputMoveX/InputMoveZ
```

为什么 Handler 不直接改位置：
- 网络包到达时间不稳定，不能把“收到一个包”当成固定模拟时间。
- 服务端需要在固定 Tick 中统一处理所有玩家输入，才能让速度、碰撞和快照节奏一致。
- 将 Handler 和模拟系统分开后，未来可以限制每 Tick 最大位移、处理碰撞、记录 `LastProcessedInputTick`，并广播同一时刻的房间快照。

验证：
- `Server/Hotfix/Hotfix.csproj` 构建通过，0 警告、0 错误。
- 尚未从 Unity 发送该消息，因为客户端发送入口和服务端固定 Tick 尚未完成；当前游戏移动行为没有改变。

阶段结论：
- 服务端已经具备“接收并保存移动意图”的入口。
- 下一步是新增服务端固定 Tick 移动模拟：读取每个 `RoomPlayer` 的最新输入，更新权威位置，记录 `LastProcessedInputTick`，再广播 `G2C_PlayerSnapshotMessage`。

## 2026-08-24 - V1服务端固定 Tick 移动模拟

目标：
- 让服务端按照稳定的游戏时钟读取玩家输入，计算权威位置，而不是在网络消息到达时直接移动。
- 将移动时钟、移动常量和移动系统放在独立的 `Movement` 模块。

完成内容：
- 新增 `Server/Entity/Movement/MovementSimulationState.cs`，保存 Movement 模块自己的累计毫秒、最近更新时间、ServerTick 和低频诊断日志时间。
- 新增 `Server/Hotfix/Movement/MovementConstants.cs`：服务端模拟频率 30 Hz、固定步长约 0.033 秒、玩家速度 5 单位/秒、单次更新最多追赶 4 个 Tick。
- 新增 `Server/Hotfix/Movement/PlayerMovementSimulationSystem.cs`，继承 Fantasy `UpdateSystem<RoomManagerComponent>`，由 Fantasy 的实体更新循环驱动。
- 系统使用 `TimeHelper.Now` 累计真实经过的时间；当累计时间达到 33 毫秒时执行一次固定 Tick。
- 每个 Tick 遍历 `PlayingState` 房间的成员，读取 `InputMoveX/InputMoveZ`，更新 `PositionX/PositionZ`，并把 `LastReceivedInputTick` 记录为 `LastProcessedInputTick`。
- 服务器短暂卡顿时最多追赶 4 个 Tick，避免因为无限追赶导致更严重的卡顿。
- 每秒最多输出一次 `[Movement]` 位置诊断日志，便于初学阶段确认服务端模拟在运行，同时避免每 Tick 刷屏。

固定 Tick 的真实执行链：
```text
Fantasy UpdateSystem<RoomManagerComponent>
    -> 累计 TimeHelper.Now 的时间差
    -> 每累计约 33ms 执行一个 Tick
    -> 读取 RoomPlayer.InputMoveX/InputMoveZ
    -> Position += Input * Speed * (1/30)
    -> LastProcessedInputTick = LastReceivedInputTick
```

为什么不直接使用网络包驱动移动：
- 网络包到达时间会受到延迟、抖动和批量到达影响；如果每个包移动一次，玩家速度会随网络状况变化。
- 固定 Tick 让每次位置计算使用相同的时间步长，所有玩家在同一个服务端节拍中更新。
- Handler 和模拟系统分离后，未来可以在固定 Tick 中统一加入碰撞、边界、死亡和战斗规则。

验证：
- `Server/Hotfix/Hotfix.csproj` 构建通过，0 警告、0 错误。
- 当前运行中的服务端进程仍使用旧 DLL；要观察 `[Movement]` 日志，需要重启服务端加载新构建结果。
- 位置快照广播和 Unity 客户端输入发送尚未接入，所以现在还不能验证两个客户端的位置一致性。

阶段结论：
- 服务端已经拥有独立运行的固定 Tick 权威位置计算模块。
- 下一步是将每个房间的权威位置组装成 `G2C_PlayerSnapshotMessage` 并广播给所有客户端。

## 2026-08-24 - V1固定 Tick 代码教学注释补充

本次没有改变运行逻辑，专门为初学者补充代码解释：

- `MovementSimulationState` 说明累计时间、上次系统时间、服务端 Tick 序号和诊断日志时间分别解决什么问题。
- `MovementConstants` 解释 30 Hz、33ms 固定步长、速度单位、卡顿追赶上限和日志节流的意义。
- `PlayerMovementSimulationSystem` 逐段解释为什么 Update 不能直接等同于固定 Tick、为什么要累计时间、为什么使用 `while` 补算、为什么限制追赶次数，以及位移公式如何从“方向/速度/时间”得到位置变化。
- `C2G_PlayerInputMessageHandler` 逐段解释 Session 身份反查、房间状态校验、浮点数校验、输入去重、输入意图与最终位置的区别，以及对角线输入归一化。

重点教学结论：
```text
InputTick             = 客户端给输入操作的序号
ServerTick            = 服务端固定模拟时钟的序号
LastReceivedInputTick = 服务端网络层已经收到的最新输入序号
LastProcessedInputTick= 服务端固定 Tick 已经使用过的输入序号
```

`LastProcessedInputTick` 已随位置快照发送到客户端并保存下来；当前远端位置显示暂不使用它。它是下一步实现本地预测确认、回滚和重放的基础。

## 2026-08-24 - 服务端模块目录规范

约定：
- 服务端代码和客户端一样按模块拆分，不把所有代码集中在单一脚本或单一目录中。
- `Server/Entity/<Module>` 保存该领域的服务端权威实体和数据，例如 `Entity/Room/Room.cs`、`Entity/Room/RoomPlayer.cs`。
- `Server/Hotfix/<Module>` 保存该领域的 Handler、扩展方法和可热更新业务逻辑，例如房间请求处理器在 `Hotfix/Room`，玩家输入处理器在 `Hotfix/PlayerInput`。
- `Tools/NetworkProtocol` 保存 `.proto` 源文件；`Server/Entity/Generate/NetworkProtocol` 和 Unity 客户端 `FantasyNetScripts/Generate/NetworkProtocol` 只保存导出器生成文件。
- 玩家输入 Handler 已移动到 `Hotfix/PlayerInput`。它虽然调用房间注册表确认身份，但业务职责是“接收玩家输入”，不属于房间生命周期；后续固定 Tick、移动计算和位置广播会独立建立 `Hotfix/Movement` 模块。

为什么这样分：
- 房间生命周期和实时移动是两个不同问题。房间负责“谁在房间里”，移动模块负责“玩家每个 Tick 如何改变位置”。
- 分目录后，学习和排错时可以先定位领域，再阅读该领域的数据、Handler 和系统，不需要在一个大文件中搜索所有逻辑。
- 生成代码与手写业务代码隔离，重新导出协议时不会覆盖业务实现。

## 2026-08-24 - 项目级模块边界长期约定

用户确认后续开发必须保持模块职责清晰，约定升级为整个项目的长期规范：

- 新功能先做模块归属判断，再创建或选择目录；不能为了少建文件夹，把玩家输入、移动、战斗等代码放进房间模块。
- 一个模块可以包含多个脚本，但每个脚本要有明确的单一主要职责。复杂职责要拆成新的脚本，而不是继续扩大现有脚本。
- 数据层、网络协议适配层、业务 Handler、固定 Tick/System 和 Unity ECS 桥接层分开维护。
- 跨模块只通过窄接口、扩展方法或纯数据交互，避免一个模块直接修改另一个模块的内部状态。
- 生成代码只能由导出器更新；手写业务代码不能放入生成目录，生成文件也不能手工修补。
- 服务端模块和客户端模块都遵循相同原则：目录名称表达业务领域，文件名称表达具体职责。
- 每次推进都检查目录归属，并同步开发状态、开发日志和必要的网络架构 HTML。

这条规范的目的不是增加目录数量，而是让以后定位问题时可以先回答“问题属于哪个模块”，再阅读该模块的代码，避免网络、房间、移动和 ECS 逻辑互相缠绕。

## 2026-08-24 - V1服务端位置快照广播与客户端接收

本次把固定 Tick 的权威位置真正送到了客户端，但仍然停留在“网络数据接收验证”阶段，没有提前把高频网络消息塞进 ECS Job。

服务端执行链：
```text
PlayerMovementSimulationSystem
    -> ServerTick++
    -> SimulatePlayingRooms 更新所有 RoomPlayer.PositionX/Z
    -> PlayerSnapshotBroadcastHelper.BroadcastPlayingRooms
    -> 为每个有效 Session 创建独立的 G2C_PlayerSnapshotMessage
    -> 填入房间内所有 RoomPlayer 的位置和 LastProcessedInputTick
    -> Session.Send(message)
```

新增 `Server/Hotfix/Movement/PlayerSnapshotBroadcastHelper.cs`：
- 只处理 Movement 模块的“权威状态 -> 网络消息”转换，不承担房间规则和输入处理。
- 只广播 `Room.PlayingState` 房间，等待大厅不会产生位置快照。
- 每个 Session 使用独立消息实例。Fantasy 消息来自对象池，不能把同一个消息对象交给多个连接。
- 快照在完成整个房间的移动 Tick 后生成，因此同一条消息中的玩家位置都属于同一个 `ServerTick`。

客户端执行链：
```text
G2C_PlayerSnapshotMessageHandler.Run
    -> 检查 FantasyNetworkManager 是否存在
    -> 检查 message.RoomId 是否仍是当前房间
    -> FantasyNetworkManager.SetPlayerPositionSnapshots
    -> 复制为 NetworkPlayerPositionSnapshot
    -> CurrentPlayerPositions 提供给后续 Movement/ECS Bridge
```

新增 `Assets/Scripts/FantasyNetScripts/Movement/`：
- `G2C_PlayerSnapshotMessageHandler.cs` 只负责网络消息入口和房间校验。
- `NetworkPlayerPositionSnapshot.cs` 只保存 `RoomPlayerId`、位置和已处理输入序号等纯值数据。
- `FantasyNetworkManager.CurrentPlayerPositions` 保存最近一份客户端快照；收到旧 `ServerTick` 时丢弃，避免晚到消息倒退位置。
- 当前每秒输出一次 `[FantasyNetMovement]` 诊断日志，确认 `ServerTick`、成员数和位置确实在变化，不会每个 30Hz Tick 刷屏。

本次没有修改 `.proto`，所以不需要再次运行协议导出器；生成代码仍然保持只由导出器管理。

教学重点：
- 服务端 `RoomPlayer.PositionX/Z` 是权威位置；客户端收到的 `NetworkPlayerPositionSnapshot` 是它的只读复制品。
- `LastProcessedInputTick` 不是位置本身，而是服务端告诉客户端“我已经使用到哪个输入序号”的确认点。
- 现在先验证“服务端固定 Tick -> 网络快照 -> 客户端纯数据”的链路，下一步才是把这些数据按 `RoomPlayerId` 应用到远端 ECS 实体。

验证：
- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore` 通过，0 警告、0 错误。
- Unity 端需要重新导入新增脚本并在服务端重启后观察 `[FantasyNetMovement] 收到服务端位置快照` 日志。

排查补充：如果客户端没有收到快照，服务端会同时输出两类低频诊断：
- `[Movement] System active`：确认 `UpdateSystem<RoomManagerComponent>` 正在被 Fantasy 每帧调用。
- `[Movement] Snapshot broadcast`：确认固定 Tick 已执行，并统计当前 `Playing` 房间数量。
如果第一类没有出现，问题在服务端实体 UpdateSystem 注册/生命周期；如果第一类出现但第二类没有出现，说明固定 Tick 没有推进；如果第二类出现且 `PlayingRooms=1`，再检查客户端 Handler 或协议接收链路。

## 2026-08-24 - V1移动循环改用Fantasy Scene定时器

实际测试发现，房间已经进入 `RoomState=2`，但 `UpdateSystem<RoomManagerComponent>` 没有进入可观察的更新回调，因此服务端没有产生固定 Tick 和位置快照。这个现象与客户端脚本无关，问题发生在服务端移动循环的触发入口。

本次调整：
- `C2G_StartRoomRequestHandler` 在房间成功进入 `PlayingState` 后调用 `PlayerMovementSimulationRunner.StartFixedTick`。
- Movement 模块使用 `roomManager.Scene.TimerComponent.Net.RepeatedTimer(33, ...)` 注册一个 Scene 级重复定时器。
- 每次定时器回调推进一个 `MovementServerTick`，执行所有 Playing 房间的移动模拟，然后广播位置快照。
- `MovementSimulationState` 保存 `TimerId` 和 `ServerTick`，确保同一个 Scene 只注册一次定时器，并让服务端 Tick 不依赖网络包序号。
- 删除旧的 `PlayerMovementSimulationSystem.cs` 和基于 `UpdateSystem` 的时间累计逻辑，避免项目同时存在两套移动入口。

为什么改用定时器：
- Fantasy 的 `TimerComponent.Net` 是服务端 Scene 官方提供的时间调度设施，和 MultiThread Scene 的调度器生命周期一致。
- 33ms 回调对应约 30Hz；移动计算仍使用固定 `MovementConstants.TickDeltaTime`，不会因为输入包到达次数改变速度。
- 这一步只是整理“谁触发固定 Tick”，没有改变输入校验、权威位置公式或快照协议。

新的验证日志顺序：
```text
[Movement] Fixed Tick timer started: IntervalMs=33
[Movement] System active: ServerTick=30, Rooms=1
[Movement] Snapshot broadcast: ServerTick=30, PlayingRooms=1
[FantasyNetMovement] 收到服务端位置快照: ServerTick=30, Players=2
```

验证：`dotnet build ECSSurvioursServer/Server/Main/Main.csproj --no-restore` 通过，0 警告、0 错误。服务端需要由用户停止旧进程后重新启动最新构建结果；本助手不会启动服务端。

## 2026-08-24 - V1服务端断线生命周期

问题：
- 两个客户端均断线后，服务端仍保留 `RoomPlayer`、`RoomManagerComponent.Rooms` 和 `Room.State=Playing`。
- Movement 的 `RepeatedTimer` 是 Scene 级定时器，不会因客户端连接消失自动停止，因此仍持续打印移动和快照日志。

Fantasy 生命周期入口：
```text
KCP 主动断开 / 心跳超时 / 网络异常
    -> Fantasy 网络层调用 Session.Dispose()
    -> Entity.Dispose() 调用 DestroySystem<Session>
    -> SessionRoomLifecycleSystem.Destroy(session)
```

完成内容：
- 新增 `Server/Hotfix/Room/SessionRoomLifecycleSystem.cs`，继承 `DestroySystem<Session>`。这是服务端的真实断线入口，而不是等待客户端发送“离开房间”协议。
- `RoomPlayer` 新增 `SessionId`。原因是 `Session.Dispose()` 进入 `DestroySystem` 时，`EntityReference<Session>.Value` 已因 `RuntimeId` 失效而返回 null，清理逻辑必须使用创建成员时保存的纯值 ID。
- `RoomManagerComponentExtensions.TryRemoveDisconnectedSession` 完成幂等清理：删除 `SessionId -> RoomId` 索引、移除并销毁 `RoomPlayer`、最后一人离开时销毁 `Room`。
- 房间保留成员时，若离开者是房主，选择仍在线成员作为临时房主；随后调用 `RoomStateBroadcastHelper.Broadcast` 推送更新后的成员名单。
- 客户端 `G2C_RoomStateMessageHandler` 现在先直接写入 `FantasyNetworkManager`，再交给 `RoomPanel` 呈现 UI；不再把网络成员快照更新错误地依赖于可见的 RoomPanel。进入 GameScene 后该面板隐藏时，留在房间的客户端仍能更新成员快照。
- 客户端 `FantasyNetworkManager.OnConnectDisconnect` 已有清空房间身份/成员快照/位置快照的逻辑；留在房间的客户端收到新的房间广播后，`NetworkRemotePlayerSpawnSystem` 会发现成员快照少了对应 ID，并销毁该远端 ECS 实体。
- `PlayerMovementSimulationRunner.StopIfNoPlayingRooms` 在没有任何 `PlayingState` 房间时，通过 `TimerComponent.Net.Remove(ref TimerId)` 停止 Scene 级 30Hz 定时器并释放 `MovementSimulationState`。

断线后的完整数据流：
```text
断线 Session
    -> DestroySystem<Session>
    -> 按保存的 SessionId 找到 RoomPlayer
    -> 删除 RoomPlayer 和 SessionId 索引
    -> 房间仍有人：广播新 RoomState
        -> 留在房间的客户端更新 NetworkRoomMember Buffer
        -> NetworkRemotePlayerSpawnSystem 清理离开的 RemotePlayerTag 实体
    -> 房间无人：销毁 Room
    -> 没有 Playing 房间：停止 Movement RepeatedTimer
```

当前 V1 边界：
- 一名玩家在对局中断线时，剩余玩家仍留在 Playing 房间。这避免了“断线后服务端资源永远残留”，但还没有定义多人游戏的最终胜负规则。
- 暂不实现自动重连、保留断线玩家实体、断线倒计时或重连恢复；这些都依赖未来的全局 AccountId/登录体系，不能用现在临时的 SessionId 或 RoomPlayerId 伪造。

验证：
- `dotnet build ECSSurvioursServer/Server/Main/Main.csproj --no-restore` 通过，0 警告、0 错误。
- 服务端由用户自行重启后测试；本助手未启动或停止服务端。

## 2026-08-24 - 调整本地断线联调超时

- `Server/Entity/Fantasy.config` 的 `session.idleTimeout` 从 60 秒调整为 10 秒，`idleInterval` 保持 5 秒。
- 当 Unity Play Mode 被直接停止且客户端未正常发送 KCP Disconnect 报文时，服务端会在约 10 到 15 秒后通过空闲检测调用 `Session.Dispose()`，随后进入房间成员清理和 Movement 定时器停止流程。
- 该参数只用于当前本地联调；它不是玩家主动退出房间的实现。主动退出应在后续使用独立的离房 RPC，立即清理成员但保留网络 Session。

## 2026-08-24 - 修复断线后 Movement 定时器未停止

现象：服务端已输出 `Removed empty room after disconnect`，后续仍输出 `PlayingRooms=0` 的位置快照和 Movement 日志。

原因：
- `StartFixedTick` 原先使用 `Entity.Create<MovementSimulationState>(scene)` 创建了独立根实体。
- `StopIfNoPlayingRooms` 则使用 `scene.GetComponent<MovementSimulationState>()` 查找 Scene 组件。
- 两种归属模型不一致，停止方法找不到保存 `TimerId` 的状态实体，因此未调用 `TimerComponent.Net.Remove`。

修复：
- `StartFixedTick` 改为 `roomManager.Scene.GetOrAddComponent<MovementSimulationState>()`。
- Movement 状态现在是 Gate Scene 的真正组件；启动和停止都从同一位置读取 `TimerId`。
- 最后一名成员断线后，应依次看到房间清理日志和 `Fixed Tick timer stopped: no playing rooms remain.`，之后不再出现 `PlayingRooms=0` 的周期日志。

## 2026-08-24 - V1 服务端位置快照应用到远端 Unity ECS 玩家

本次完成位置同步的客户端最后一段闭环：服务端已经广播的权威位置，不再只停留在 `FantasyNetworkManager` 的 C# 列表中，而是能够驱动另一名玩家的 Unity ECS 实体。

完整执行链：

```text
G2C_PlayerSnapshotMessageHandler
    -> FantasyNetworkManager.CurrentPlayerPositions
    -> FantasyNetworkEcsBridge.Update (Unity 主线程)
    -> NetworkPlayerPositionState + DynamicBuffer<NetworkPlayerPosition>
    -> NetworkRemotePlayerPositionSyncSystem.OnUpdate (Unity ECS)
    -> RemotePlayerTag 的 LocalTransform.Position
```

新增客户端 Movement 模块文件：

- `NetworkPlayerPositionState.cs` 定义两种纯 ECS 数据：`NetworkPlayerPositionState` 保存快照的 `RoomId`、`ServerTick` 和有效标记；`NetworkPlayerPosition` 是 DynamicBuffer 中每个房间成员的位置、`RoomPlayerId` 与 `LastProcessedInputTick`。
- `NetworkRemotePlayerPositionSyncSystem.cs` 只查询同时拥有 `RemotePlayerTag`、`NetworkRoomPlayer` 和 `LocalTransform` 的实体。它以 `RoomPlayerId` 在位置 Buffer 中匹配目标，然后直接写入 `LocalTransform.Position`。
- `FantasyNetworkEcsBridge.cs` 新建独立的“位置快照数据实体”，并只在 `ServerTick`、房间或有效性改变时重建位置 Buffer。网络管理器、Fantasy `Session` 和对象池消息始终不进入 ECS 系统。

为什么只更新远端实体：

- 本地实体由现有本地输入/ECS 移动保持即时响应；服务端快照未来会用于确认、回滚和重放，而不是每帧粗暴覆盖本地位置。
- 远端实体没有本地输入，直接显示服务端权威位置能够先验证身份映射和网络链路。此版可能有 30Hz 快照带来的轻微跳动，下一步会在同一同步入口加入插值。

本次没有修改 `.proto`，因此不需要运行协议导出器，也没有修改或重启服务端。

待 Unity 双客户端验证：

1. 用户自行启动已有服务端，两个客户端创建/加入同一房间、准备并开始。
2. 移动客户端 A 的本地玩家。
3. 在客户端 B 中确认带 `RemotePlayerTag` 的玩家移动；B 的本地玩家不应被 A 的位置覆盖。
4. 反向移动 B，确认 A 的远端实体也会移动。
5. 观察位置可能轻微跳变是当前“直接应用快照”的预期现象，不是连接故障。

## 2026-08-24 - 修复客户端只本地移动、未发送玩家输入

双客户端测试发现远端实体停留在出生点并抽动。根因不是 `NetworkRemotePlayerPositionSyncSystem` 的 `RoomPlayerId` 匹配失败，而是客户端此前没有任何代码调用生成的 `session.C2G_PlayerInputMessage(moveX, moveZ, inputTick)`：

```text
客户端本地 PlayerInputSystem 移动角色
    -> 服务端从未收到输入
    -> RoomPlayer.InputMoveX/Z 始终是 0
    -> 服务端权威 PositionX/Z 始终是出生点
    -> G2C_PlayerSnapshotMessage 正确广播“未移动的位置”
    -> 远端 ECS 只能正确地显示为未移动
```

新增 `Assets/Scripts/FantasyNetScripts/Movement/FantasyNetworkPlayerInputSender.cs`：

- 它是运行在 Unity 主线程的 MonoBehaviour，由持久化 `FantasyNetworkManager` 自动添加并跨场景保留。
- 它不重复读取键盘。现有 `PlayerInputSystem` 已将输入写入本地 `LocalPlayerTag` 的 `CharacterMoveDirection`；发送器读取这同一份数据，因此本地移动与发送给服务端的方向不会分叉。
- 每约 33ms 发送一次生成的 `C2G_PlayerInputMessage` 辅助方法。辅助方法内部创建并释放对象池消息，调用方不需要手写 `using`。
- 即使玩家松开按键，也会继续发送 `(0,0)`，让服务端覆盖旧方向并停止权威移动。
- 仅在 `RoomState=2` 的对局阶段发送，避免大厅阶段让服务端产生无意义的拒绝日志。

这次没有修改 `.proto`，因此不需要运行协议导出器，也没有启动、停止或修改服务端。下一次测试的证据链应依次是 Unity 的 `[FantasyNetMovement] 已发送本地输入`、服务端的 `[PlayerInput] First input received`，然后才是另一客户端远端实体位置变化。

## 2026-08-24 - 修复远端玩家同步后埋入地面

现象：位置同步已正确生效，但其他客户端看到的远端玩家有半个模型卡在地面中。

定位结果：

- `PlayerSpawnPoint` 的场景 Y 坐标是 `0`，表示地面平面。
- `Player.prefab` 根节点的模型中心 Y 坐标是 `1.02`，说明模型脚底应落在地面时，实体根 Transform 需要位于 `Y=1.02`。
- 服务端当前仅模拟水平移动，`RoomPlayer.PositionY` 保持默认 `0`，并通过 `G2C_PlayerSnapshotMessage` 原样发送。
- `NetworkRemotePlayerPositionSyncSystem` 以前直接写入完整服务端 Position，因而把远端实体的模型中心写到 `Y=0`。

处理：

- 新增 `FantasyNetScripts/Movement/NetworkPlayerPresentationConstants.cs`，集中定义 `PlayerCenterHeightAboveGround = 1.02f`。
- `NetworkRemotePlayerSpawnSystem` 在远端实体等待第一份快照期间，至少以该高度生成。
- `NetworkRemotePlayerPositionSyncSystem` 将服务端当前的地面位置解释为“脚底位置”，在写入远端 `LocalTransform` 前补偿模型中心高度。

这是当前平面地图 V1 的客户端表现转换，不改变服务端权威的 X/Z 位置，也不需要修改协议。未来接入坡面、跳跃或服务器权威 Y 轴物理时，服务端应模拟并发送模型中心的真实 `PositionY`，届时删除客户端的固定高度补偿，避免重复抬高。

## 2026-08-24 - V1 远端位置快照插值

目标：服务端仍以 30Hz 广播权威位置，但 Unity 的画面可能以 60、90 或更高帧率渲染。若每收到快照就直接改写远端 Transform，远端会每约 33ms 跳一次位置。

新增 `Assets/Scripts/FantasyNetScripts/Movement/NetworkRemotePlayerInterpolationState.cs`：

- 每名 `RemotePlayerTag` 实体拥有自己的 `FromPosition`、`TargetPosition`、`TargetServerTick`、插值已用时间和插值总时间。
- `NetworkRemotePlayerSpawnSystem` 创建远端实体时一并添加该状态，因此每个远端玩家独立插值，互不共用状态。
- `NetworkRemotePlayerPositionSyncSystem` 收到新的 `ServerTick` 后，把旧目标作为起点、最新服务端位置作为终点；随后每个 Unity 帧通过 `math.lerp` 计算当前位置。
- 第一个快照直接设置位置，不从临时出生位置缓慢飞过去。正常快照间隔按 30Hz 取约 33ms；若网络造成 Tick 跨度过大，单段显示时间最多限制为 0.2 秒，避免远端慢动作滑行。

显示流程：

```text
收到 ServerTick=100: 第一个快照，远端直接定位到 P100
收到 ServerTick=101: From=P100, Target=P101, Elapsed=0
接下来每个渲染帧: Display = Lerp(P100, P101, Elapsed / 33ms)
收到 ServerTick=102: From=P101, Target=P102, Elapsed=0
```

为什么远端会略微“落后”：开始 P100 -> P101 的插值时，服务端其实可能已经在计算 P102。这是有意保留一份快照缓冲，才能保证两端位置都已知并连续过渡。它解决远端视觉跳动，不修复本地玩家和服务端之间的偏差；本地预测确认、回滚和重放仍是后续独立阶段。

## 2026-08-25 V1 敌人生命与受伤权威闭环

本次先没有把现有单机武器、碰撞 Job 或伤害 Buffer 直接改成联网逻辑。敌人移动同步刚完成，若立即把所有本地武器命中接入网络，会同时混入碰撞、攻击频率、伤害数值、延迟和表现五类问题，很难确认故障究竟在哪里。因此先建立一个小而完整的验证闭环。

协议层的改动是：`EnemyState` 新增 `MaxHp` 与 `CurrentHp`，所以敌人位置快照现在同时携带位置、朝向和生命值；新增 `C2G_EnemyHitMessage`，但消息中只有 `EnemyId`。客户端不能发送“我造成了 9999 伤害”，因为任何客户端都可以修改那段本地代码或伪造网络包。它只能说“我尝试攻击这个服务端敌人”，最终是否命中和扣多少 HP 都由服务器根据自己保存的数据判定。

服务端 `Enemy` 增加最大生命和当前生命字段。生成敌人时，`EnemySimulationRunner` 根据 `EnemyConstants.GetMaxHp` 写入初始值：普通敌人 30、远程敌人 20、Boss 100。新的 `Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs` 放入独立 Combat 模块，不把战斗逻辑继续塞进 Room 或 PlayerInput。Handler 收到消息后依次执行：

1. 通过收到消息的 `Session` 找到对应 `RoomPlayer`，而不是信任客户端说自己是谁。
2. 确认房间是 `Playing`，并从该房间的 `Enemies` 字典查找 `EnemyId`。这样不能攻击其他房间的敌人，也不能攻击已经死亡的旧快照目标。
3. 用服务端保存的玩家 X/Z 与敌人 X/Z 计算平方距离，确认没有超出 `EnemyConstants.HitRange=2.5`。
4. 用服务端固定的 `HitDamage=10` 扣血，并限制同一玩家在同一个敌人模拟 Tick 最多成功一次，建立最小的重复包防护。
5. 若 HP 仍大于零，下一份敌人快照会带回新的 HP；若 HP 变为零，立刻从 `Room.Enemies` 删除并释放服务端 `Enemy`。完整快照中不再出现该 ID，客户端已有的 `NetworkEnemySpawnSystem` 会自然销毁其 ECS 显示实体。

Unity 侧没有把 Fantasy `Session` 放进 ECS。`FantasyNetworkManager` 先把对象池协议消息复制为 `NetworkEnemySnapshot` 普通 C# 数据，`FantasyNetworkEcsBridge` 再复制到 `NetworkEnemyState` Buffer，`NetworkEnemySpawnSystem` 最后写入每个远端敌人的 `NetworkEnemyHealth` 组件。当前还没有血条系统，但 HP 已经以 ECS 纯数据可供后续显示和受击表现读取。

为了先验证通信链路，网络管理器会自动添加 `NetworkEnemyHitSender`。仅在已经连接、已进入 Playing 房间且存在本地 ECS 玩家时，按 H 选择画面中最近的一名网络敌人并调用导出的 `session.C2G_EnemyHitMessage(enemyId)`。这不是本地伤害：它只发送意图，等待服务端下一份快照才会看到权威结果，因此不会影响单机模式。后续正式接入武器时，把 H 键触发替换成“本地武器命中后提交 EnemyId”的适配即可，服务端鉴权和快照同步不变。

本次修改协议后已运行 `Tools/ProtocolExportTool` 导出器，确认两端生成了 `C2G_EnemyHitMessage` 与新的生命字段。随后构建 `Server.sln --no-restore`：`Entity` 与 `Hotfix` 成功编译；`Main` 输出文件因正在运行的服务端锁定而无法写入，未尝试停止用户的服务端。停服后再做一次完整构建即可。

本次没有修改协议或服务端，也不需要运行协议导出器。待双客户端验证：持续移动时远端应连续平滑移动而非 30Hz 跳动；本地玩家仍保持原有即时移动。

## 2026-08-24 - V1 远端玩家移动朝向插值

目标：

- 在已验证的远端位置插值上同步远端玩家的可视朝向。
- 保持本地玩家继续由本地输入即时控制；不提前进入本地预测确认、回滚与重放。

改动：

- 扩展 `Assets/Scripts/FantasyNetScripts/Movement/NetworkRemotePlayerInterpolationState.cs`：每个远端实体现在额外保存 `FromRotation`、`TargetRotation` 和 `HasRotationTarget`。
- `NetworkRemotePlayerPositionSyncSystem` 在收到更高的 `ServerTick` 时，用“新位置 - 上一个权威目标位置”计算水平移动向量。向量非零时通过 `quaternion.LookRotationSafe` 生成新的目标朝向。
- 每个渲染帧使用与位置相同的 `interpolationFactor` 调用 `math.slerp`，让远端位置与朝向属于同一个快照显示片段。
- 静止时不更新目标朝向，角色会保持最后一次移动方向；第一份位置快照也保留预制体初始朝向，因为它没有上一份快照可以推导移动方向。

为什么不增加协议字段：

- 当前 `CharacterMoveSystem` 的规则是“角色面朝移动方向”，服务器的连续权威位置已经包含了这项公开结果。因此客户端可从相邻快照推导出一致朝向，不需要让客户端自行声明朝向。
- 当前方案不读取远端玩家的本地 `CharacterMoveDirection`。远端输入只存在于远端机器，其他客户端读取自己键盘会得到错误结果；快照则是所有客户端共享的服务器事实。
- 这只适用于“面朝移动方向”。以后若角色可以原地瞄准、边退边射、锁定目标或被击退，就必须在 `G2C_PlayerSnapshotMessage` 增加服务端权威的 `FacingDirection` 或 Rotation 字段，修改 `.proto` 后运行协议导出器。

本次没有修改 `.proto`、生成代码或服务端，因此不需要运行协议导出器，也没有启动或停止服务端。

待 Unity 双客户端验证：

1. 两个客户端进入同一 Playing 房间。
2. 在客户端 A 持续向不同方向移动，确认客户端 B 中带 `RemotePlayerTag` 的玩家平滑转向移动方向。
3. 松开输入，确认 B 中的远端角色停止后保持最后朝向；再反向移动，确认朝向平滑转向反方向。
4. 交换 A/B 重复测试，并确认各自本地玩家仍由原有 `CharacterMoveSystem` 即时控制。

## 2026-08-24 - V1本地预测输入缓存与服务端确认观察

目标：

- 为本地预测校正建立最小输入历史，不直接修改已经通过测试的本地 ECS 移动。
- 验证客户端发送的 `InputTick` 能通过自己的位置快照收到服务端确认。

改动：

- 新增 `Assets/Scripts/FantasyNetScripts/Movement/NetworkLocalInputHistory.cs`。
  - `NetworkLocalInputSample` 保存一条输入序号和移动方向。
  - `NetworkLocalInputHistory` 使用队列保存最近 128 条未确认输入，并通过 `ConfirmThrough` 删除 `LastProcessedInputTick` 之前的记录。
  - 缓存是普通 C# 网络状态，不放进 ECS；未来回滚系统仍从这里取得要重放的输入。
- 修改 `FantasyNetworkPlayerInputSender`：生成 `inputTick` 后，先调用 `FantasyNetworkManager.RecordLocalInput` 保存与协议完全相同的方向和序号，再调用导出器生成的 `C2G_PlayerInputMessage` 辅助方法发送。
- 修改 `FantasyNetworkManager.SetPlayerPositionSnapshots`：找到当前 `RoomPlayerId` 的本地位置快照，读取 `LastProcessedInputTick` 并确认输入缓存；每秒输出一次 `[FantasyNetPrediction] 输入确认观察`。
- 换房、断线、连接失败和关闭 Domain Reload 的 Play Mode 重置都会清空输入历史，避免把旧房间输入带入新生命周期。

当前执行链：

```text
本地 CharacterMoveDirection
    -> FantasyNetworkPlayerInputSender 分配 InputTick
    -> NetworkLocalInputHistory 保存输入样本
    -> C2G_PlayerInputMessage 发送
    -> 服务端固定 Tick 计算并写入 LastProcessedInputTick
    -> G2C_PlayerSnapshotMessage 返回所有玩家位置
    -> FantasyNetworkManager 找到本地 RoomPlayerId
    -> ConfirmThrough 删除已确认输入并输出 PendingInputs
```

教学重点：

- 输入缓存保存的是“客户端曾经做过的预测依据”，不是服务端状态，也不能代替服务端位置。
- `LastProcessedInputTick=22` 当前表示服务端最近使用的输入序号，不保证输入 `20、21、22` 被逐条模拟；因为服务端 `RoomPlayer` 目前只保留最新移动方向，网络包批量到达时中间序号可能被跳过。
- 因此本次只完成确认观察，不能马上把所有大于确认号的记录按一次 Tick 全部重放，否则可能造成客户端重复移动。下一步需要先定义与当前“最新输入状态”模型一致的校正策略，再决定是否改为服务端输入队列。

验证方式：

- 用户自行启动服务端，两个客户端进入同一 Playing 房间并移动本地玩家。
- Unity Console 应每秒看到 `[FantasyNetPrediction] 输入确认观察`，其中 `ConfirmedInputTick` 会随移动输入增长，`PendingInputs` 通常保持在少量范围内。
- 本次代码不修改本地 `LocalTransform`，所以现有本地即时移动和远端位置/朝向插值行为应保持不变。

本次没有修改 `.proto`、生成协议代码或服务端，也没有启动或停止服务端。下一步是把服务端权威位置与本地玩家当前 ECS 位置建立可观测的误差比较，然后再实现校正和重放。

## 2026-08-24 - V1本地玩家预测校正与未确认输入重放

目标：

- 使用已经收到的服务端权威位置，修正本地预测逐渐产生的误差。
- 校正后重新应用服务端尚未确认的本地输入，保持本地操作的即时性。

完成内容：

- 新增 `NetworkLocalPlayerPredictionState.cs`：
  - `NetworkLocalInput` 是 Bridge 写入的纯 ECS 输入元素。
  - `NetworkLocalPlayerPredictionState` 保存当前服务器 Tick、确认 Tick 和已经应用过的快照 Tick。
  - `NetworkLocalPlayerPredictionConstants` 与服务端保持 `5单位/秒、30Hz、1/30秒` 参数一致。
- 新增 `NetworkLocalPlayerPredictionSystem.cs`，放在客户端 `FantasyNetScripts/Movement` 模块：
  - 只查询 `LocalPlayerTag`，不会把服务端本地玩家快照误写到 `RemotePlayerTag`。
  - 每个服务端 Tick 只处理一次；重复渲染帧不会重复回滚。
  - 比较当前本地 X/Z 与服务端 X/Z，误差不超过 `0.1` 时保留当前预测，避免浮点误差造成抖动。
  - 误差超过阈值时先回滚到权威 X/Z，再按输入缓存顺序重放未确认输入；Y 保留客户端当前值，因为服务端当前 PositionY=0 表示地面坐标。
  - 回滚前清零 `PhysicsVelocity.Linear`，防止旧速度在校正后额外推动一次。
- `FantasyNetworkEcsBridge` 新增预测数据实体，把网络管理器的待确认输入复制为 `DynamicBuffer<NetworkLocalInput>`；Session 和 Queue 本身仍留在网络层。
- 重放输入的方向裁剪已与服务端 `C2G_PlayerInputMessageHandler.TryNormalizeInput` 对齐：只有长度超过 1 才缩放，手柄半速输入不会被错误变成全速。

数据流：

```text
G2C_PlayerSnapshotMessage
    -> FantasyNetworkManager 确认并删除 <= LastProcessedInputTick 的输入
    -> FantasyNetworkEcsBridge 复制剩余输入到 NetworkLocalInput Buffer
    -> NetworkLocalPlayerPredictionSystem 找到 LocalPlayerTag
    -> 比较本地预测位置与服务端权威位置
    -> 误差过大：回滚权威位置
    -> 按未确认输入重放
    -> 保留本地即时操作结果
```

教学重点：

- “回滚”不是把整个 ECS World 倒退，而是只把本地玩家恢复到服务器确认的那一刻，再重放尚未确认的本地移动输入。
- 服务器确认号来自本地玩家自己的 `RoomPlayerId` 条目；远端玩家的 `LastProcessedInputTick` 不能用于本地回滚。
- 当前服务端只保存最新移动方向，所以确认号可能跳过中间输入。V1 将输入视为连续移动状态样本进行重放；严格的逐条指令回滚需要后续服务端输入队列或服务端 Tick 输入协议。

验证方式：

1. 用户自行启动服务端，两个客户端进入同一 Playing 房间。
2. 持续移动客户端 A，观察 A 本地和 B 远端的位置；A 的 Console 可能每秒出现 `[FantasyNetPrediction] 本地位置已校正并重放`。
3. 松开输入，确认停止后不会持续漂移；再反向移动，确认本地和远端最终收敛。
4. 使用摇杆或非满幅方向输入，确认速度不会因为重放被提升为全速。
5. 观察客户端原有 `[FantasyNetMovement]` 和 `[FantasyNetPrediction] 输入确认观察` 日志仍正常，且没有每帧重复校正日志。

本次没有修改 `.proto`、生成代码或服务端，也没有启动或停止服务端。Unity Play Mode 是本次最终行为验证入口；若出现持续抖动，应记录 `Error`、`ReplayedInputs` 和服务端/本地位置后再调整阈值或输入语义。

补充修正：预测状态中的 `LastAppliedServerTick` 只属于当前房间。换房、断线后重新入房或重新开始对局时，新房间的服务端 Tick 可能从较小值重新开始；`FantasyNetworkEcsBridge` 现在检测 `RoomId` 变化并将预测游标重置为 `-1`，避免新房间的首批位置快照被旧房间的 Tick 过滤掉。

## 2026-08-25 - V1 Play Mode 重启后的旧房间状态隔离

现象：服务端保持运行时，客户端创建并开始一局后停止 Play Mode，马上重新进入 Play Mode 并创建房间，偶发直接进入 GameScene。

分析：服务端使用 Session 空闲超时清理断线成员，所以停止 Play Mode 后旧 Session 和旧 Room 可能暂时保留约 10～15 秒。这是正常的断线清理窗口；服务端 `TryCreateRoom` 会为新的 Session 创建新的 Waiting 房间，不会把旧房间状态复制给新房间。真正危险的是旧连接或旧房间广播晚到客户端后，被客户端无条件当成当前房间状态处理。

修正：

- `FantasyNetworkManager.IsCurrentSession` 用 SessionId 确认消息属于当前连接。
- `FantasyNetworkManager.IsCurrentRoomState` 要求消息 RoomId、当前 RoomPlayerId 和成员快照同时匹配。
- `G2C_RoomStateMessageHandler` 在写入网络快照或调用 RoomPanel 前丢弃旧连接/旧房间消息。
- `RoomPanel.ApplyServerRoomState` 增加第二层防御，只有当前房间的 Playing 状态才允许加载 GameScene。
- 创建、加入和开始房间的成功 Handler 使用 Fantasy `MessageRPC` 支持的提前 `reply()`，先发送 RPC 响应，再广播房间状态，保证客户端先拿到当前 RoomId/RoomPlayerId。

根因修正：Fantasy `Entity.Create<T>` 默认从 Entity 对象池取得实例，复用实例时不会重新执行 C# 字段初始化器。上一局的 `Room.State=PlayingState(2)` 被复用到下一局后，服务端虽然只打印 `[Room] Created`，但首次广播会被计算成 `RoomState=2`，客户端因此直接加载 GameScene。`RoomManagerComponentExtensions` 现在在创建房间时显式重置 `Room.State`、名称、人数、房主 ID、成员集合，并通过 `ResetRoomPlayer` 重置成员的准备、位置、输入和确认序号。

验证重点：重新进入 Play Mode 后查看 Console。若出现 `[FantasyNetRoom] 忽略旧连接的房间状态` 或 `忽略非当前房间状态`，说明延迟消息被正确拦截；新建房间应先收到自己的新 RoomId，只有服务端对该 RoomId 广播 `RoomState=2` 后才进入 GameScene。服务端仍由用户手动启动，本次没有启动或停止服务端，也没有修改 `.proto` 或生成协议代码。

## 2026-08-25 - V1网络与移动同步代码瘦身

目标：

- 在移动同步已经完成后，清理此前逐步加法开发产生的重复字段和重复代码。
- 保持协议、房间规则、断线生命周期、服务端固定 Tick、远端插值和本地预测回滚的行为完全不变。

改动：

- `FantasyNetworkEcsBridge`：五个网络数据实体合并为一个 `networkStateEntity`。组件和 DynamicBuffer 类型没有改变，所以 `SystemAPI.TryGetSingletonEntity<T>` 和其他 ECS 系统仍按原类型读取；这个实体只是网络状态容器，不是服务端玩家实体。
- `FantasyNetworkEcsBridge`：将只用于日志节流的多组 `hasPublished/lastPublished` 字段压缩为连接状态、身份和成员三个签名值；位置 Buffer 使用精确的房间/Tick/有效性游标去重。日志签名只避免重复输出，位置游标只避免复制同一个 `ServerTick`，不会改变消息接收或移动计算。
- `FantasyNetworkManager`：删除没有任何外部调用方的 `PendingLocalInputCount`。预测系统继续通过 `CopyPendingInputs` 获取完整的未确认输入副本，输入确认仍由 `ConfirmedInputTick` 表示。
- `RoomManagerComponentExtensions`：`TrySetReady` 和 `TryStartRoom` 统一复用 `TryGetRoomPlayer`。服务端仍然只信任收到消息的 Fantasy `Session`，客户端不能通过协议字段操作其他成员。
- `RoomStateBroadcastHelper`：删除重复的等待/可开始状态常量，直接使用 `Room` 实体的状态常量，避免两处定义未来产生不一致。
- 保留所有对象池消息的 `using`/`Dispose` 生命周期、旧 Session 防污染校验、RoomPlayer 重置、输入方向裁剪、固定 Tick 移位公式和预测重放规则。

为什么这样做：

- 网络层的 C# 快照、ECS 纯数据和服务端 Entity 仍然是三层边界；瘦身只减少“保存方式”的重复，不把三种数据强行合并。
- Bridge 的签名字段属于诊断优化。即使签名发生碰撞，最多只影响一条重复日志或一次重复复制，不会改变房间状态和玩家位置；真正的网络数据仍每次由管理器按 `RoomId/ServerTick` 校验和更新。
- Session 反查集中后，准备、开始和输入模块使用同一身份入口，初学者只需掌握一条“Session -> Room -> RoomPlayer”安全链路。

验证：

- 服务端执行 `dotnet build Server.sln --no-restore`，结果为 0 警告、0 错误。
- 未启动或停止服务端，未修改 `.proto` 和任何导出协议文件。
- Unity Editor 仍需用户回归验证创建/加入/准备/开始、双客户端远端插值、本地预测回滚、断线清理和重复 PlayMode。确认这些行为后，本轮网络瘦身才算完成。

## 2026-08-25 - V1清除房间状态重复写入

问题：

- `G2C_RoomStateMessageHandler` 收到房间广播后已经调用 `FantasyNetworkManager.SetRoomState` 和 `SetRoomMembers`。
- `RoomPanel.ApplyServerRoomState` 随后又重复调用同样两个方法，导致每次广播都重复清空并重建客户端成员快照。

改动：

- 保留 Handler 作为唯一的房间网络状态写入入口。
- 删除 `RoomPanel` 中重复的 `SetRoomState` 和 `SetRoomMembers` 调用。
- RoomPanel 现在只负责读取已保存的消息并更新 UI、准备状态和场景显示；旧房间边界校验仍然保留。

意义：

- 房间网络数据只有一个明确写入点，后续 ECS Bridge、远端玩家生成系统读取的都是同一份网络快照。
- 不改变协议、房间规则、断线清理或 GameScene 切换条件，只删除重复的数据复制。

验证：

- 本次未修改 `.proto`、生成代码或服务端，也没有启动/停止服务端。
- 需要在 Unity 中验证创建、加入、准备、开始、断线成员广播和进入游戏后的远端实体清理。

## 2026-08-25 - V1网络变量和方法命名简化

背景：

- 网络功能逐步增加后，部分名称包含重复语义，例如 `CurrentRoomPlayerId`、`CurrentPlayerPositions` 和 `SetPlayerPositionSnapshots`。
- 对中文开发者来说，这些名称会增加阅读成本，也让跨脚本调用显得笨重。

改动：

- `CurrentRoomId`、`CurrentRoomPlayerId`、`CurrentRoomState`、`CurrentRoomMembers`、`CurrentPlayerPositions`、`CurrentServerTick` 分别简化为 `RoomId`、`RoomPlayerId`、`RoomState`、`RoomMembers`、`PlayerPositions`、`ServerTick`。
- `SetRoomIdentity`、`SetRoomMembers`、`SetRoomState`、`SetPlayerPositionSnapshots`、`RecordLocalInput`、`CopyPendingLocalInputs` 分别简化为 `SetIdentity`、`SetMembers`、`SetState`、`SetPositions`、`RecordInput`、`CopyPendingInputs`。
- 管理器内部的 `ResetLocalConnectionState`、`ResetAndStartForCurrentPlayMode` 等方法改为更短的 `ResetConnection`、`ResetAndStart`；Fantasy 连接回调名称保持不变，便于对照框架生命周期。
- ECS Bridge 的序列化字段从 `connectionTest` 改为 `network`，通过 `FormerlySerializedAs` 兼容已有 Unity 场景数据。
- 同步更新网络架构 HTML 的当前示例，并将房间状态写入职责说明为 Handler 写入、RoomPanel 展示。

命名原则：名称要短，但必须保留领域含义；`RoomPlayerId`、`Session`、`Network...System` 等能表达业务职责的名称不缩写。生成协议类和字段不改，避免破坏导出器契约。

验证：

- 已全局扫描客户端网络代码，旧公开属性和方法名没有残留（仅历史开发日志可能保留旧名作为变更记录）。
- 需要在 Unity 中重新导入并确认现有场景/预制体引用正常，再验证连接、房间和移动同步流程。

## 2026-08-25 - V1正式武器命中意图适配

背景：

- 上一阶段用 `H` 键选择最近网络敌人，只验证了“消息发送 -> 服务端扣血 -> 敌人快照”的闭环；正式武器仍只识别单机 `EnemyTag`。
- 远端敌人如果没有 `PhysicsCollider`，直线子弹、环绕武器和领域武器就无法沿用现有 ECS 命中检测。

改动：

- 新增 `NetworkEnemyHitIntent` Buffer。它是 ECS 与 Fantasy Session 之间的纯数据桥，只保存服务端 `EnemyId`。
- `NetworkEnemyHitIntentSetupSystem` 在本地玩家出现时添加这个 Buffer，不改动核心 `PlayerAuthoring`，因此单机仍不依赖 Fantasy。
- `NetworkEnemyHitSender` 删除 `H` 键和“最近目标”逻辑，改成每帧读取 Buffer、按 EnemyId 去重并发送生成的 `C2G_EnemyHitMessage`，发送后清空 Buffer。
- 直线子弹、环绕武器和领域武器现在同时识别单机敌人与网络敌人：单机继续写入 `DamageThisFrame`；网络敌人只写命中意图，不在客户端扣血。
- 直线子弹额外保存创建它的本地玩家 Entity，确保命中网络敌人时能把意图写回正确玩家的 Buffer。
- 远端敌人保留 `PhysicsCollider`，使用零速度运动学 `PhysicsMass/PhysicsVelocity`，只用于本地命中检测，不参与本地动态物理移动。
- 服务端保存最近一次命中的 `EnemyId`，同一玩家同一服务端 Tick 的同一目标重复包只处理一次，但同 Tick 的不同目标仍可被范围攻击分别命中。

为什么这样做：

- ECS Job 不能直接操作 Fantasy Session，所以武器和网络发送必须分成两层。武器只负责“我看到了命中”，发送器才负责“把意图变成网络消息”。
- 客户端的碰撞和武器伤害数值都可能被修改，服务端仍按自己的目标、距离和固定伤害规则裁决，快照才是最终结果。
- 通过同一个 `EnemyId` 协议继续复用既有服务端 Handler，不增加协议字段，也不需要重新导出协议。

验证：

- 未启动或停止服务端，未修改 `.proto` 和生成代码。
- 需要 Unity 双客户端进入 Playing，确认正式直线/环绕/领域武器命中网络敌人时服务端出现 `Hit accepted`，双方 HP 快照同步，HP 归零后敌人从双方 ECS 中清理。

## 2026-08-25 - V1命中发送器的 Play Mode 生命周期兜底

问题：

- `NetworkEnemyHitSender` 是运行时由 `FantasyNetworkManager` 自动添加的组件，因此不会预先显示在场景文件中。
- 当 Unity 关闭 Scene Reload 时，持久化的网络管理器不会重新执行 `Awake`；需要保证重复进入 Play Mode 后仍然具有输入和命中消息的发送出口。

改动：

- `FantasyNetworkManager.StartManagers` 在重新登记网络管理器后调用 `EnsureInput`。
- `EnsureInput` 会补齐 `FantasyNetworkPlayerInputSender` 和 `NetworkEnemyHitSender`，已经存在时不重复创建。

意义：

- 命中发送器和网络管理器同挂在同一个跨场景对象上，无需手动挂在 `GameScene`、玩家预制体或敌人预制体。
- 该改动只保证适配器存在，不改变碰撞检测、命中协议、服务端扣血或客户端表现逻辑。

验证：

- 未启动或停止服务端，未修改 `.proto` 与生成代码。
- 需要 Unity 重新编译后进入联机对局，确认 Console 出现 `[FantasyNetCombat] 已发送武器命中意图`，服务端出现 `[Combat] Hit accepted`。

## 2026-08-25 - V1联机 Circle 武器触发修正

问题定位：

- `NetworkEnemyHitSender` 并不是漏挂。`FantasyNetworkManager.EnsureInput` 会自动添加它；只有 ECS 已经写入命中意图后，发送器才会输出 Combat 日志。
- 远端敌人实例化时曾移除 `PhysicsMass` 和 `PhysicsVelocity`。Circle 预制体本身也是没有 Rigidbody 的触发器，因此两者都会被 Unity Physics 视为静态碰撞体。
- 两个静态碰撞体重叠不会产生 `TriggerEvent`，所以 `CircleBulletAttackJob` 没有机会写入 `NetworkEnemyHitIntent`，客户端发送器和服务端 Handler 都没有日志。

修正：

- 远端敌人现在保留 `PhysicsCollider`，并从其 Collider 的 `MassProperties` 创建 `PhysicsMass.CreateKinematic`。
- 远端敌人保留或补上零速度 `PhysicsVelocity`，让它参与触发事件计算。
- 运动学质量意味着敌人不会被本地玩家或武器推走；其位置依旧完全由服务端快照插值系统控制，不会改变服务端权威移动。

验收顺序：Circle 与网络敌人重叠后，客户端应先输出 `[FantasyNetCombat] 已发送武器命中意图`，服务端随后输出 `[Combat] Hit accepted`；下一份敌人快照的 `CurrentHp` 减少，HP 归零后双方清理该 EnemyId。

验收结果：

- Unity 双客户端测试通过，Circle 武器可以正常命中网络敌人。
- 服务端权威扣血正常，敌人达到 0 HP 后死亡。
- 两个客户端都能收到一致的生命值变化和敌人移除结果。

## 2026-08-25 - V1联机角色与武器选择接入

目标：

- 在原有大厅准备和正式对局之间插入角色/武器选择阶段。
- 让服务端保存并校验最终选择，客户端只依据服务端广播的结果生成本地和远端角色。

状态机：

1. `Waiting(0)`：沿用大厅的全员准备规则。房主点击开始且所有成员 `IsReady=true` 后，服务端进入 `Selecting(1)`。
2. `Selecting(1)`：普通成员提交 `CharacterId + WeaponId` 后点击准备，写入 `IsLoadoutReady=true`。房主显示开始按钮。
3. 房主再次点击开始：服务端确认每人都有有效配置，且所有非房主成员已确认；通过时把房主也设为已确认，并在同一服务端方法中切换到 `Playing(2)`。这是原子的，客户端无法在检查与开局之间插入一次改配置操作。

协议与服务端：

- `OuterMessage.proto` 新增 `C2G_SelectLoadoutRequest/G2C_SelectLoadoutResponse` 和 `C2G_SetLoadoutReadyMessage`，扩展 `RoomPlayerState` 的角色、武器和选择准备字段。
- 已在 `Tools/ProtocolExportTool` 执行 `dotnet Fantasy.ProtocolExportTool.dll export --silent`。生成的协议文件由导出器维护，未手工修改。
- `Server/Hotfix/CharacterSelection/LoadoutCatalog.cs` 是服务端允许配置的白名单。服务器不访问 Unity SO/Prefab；它只接受白名单中的稳定 ID。
- `RoomManagerComponentExtensions.TryAdvanceRoom` 负责两个阶段的房主开始规则；`TrySelectLoadout` 和 `TrySetLoadoutReady` 始终从 Fantasy `Session` 反查当前 `RoomPlayer`，不接受客户端声称的成员身份。

客户端与 ECS：

- `CharacterAndWeaponSelectPanel` 使用已生成的 `Session.C2G_SelectLoadoutRequest(...)` 和 `Session.C2G_SetLoadoutReadyMessage(...)`。RPC 响应和房间广播均以服务端结果为准。
- 选择面板在一次“配置 RPC -> 准备消息/开始 RPC”流程完成前禁用操作按钮，避免网络延迟下的双击并发请求；`UIManager` 在进入 `GameScene` 或回到 `MainScene` 时也会隐藏缓存的选择面板，防止持久化 `GlobalCanvas` 残留上一局 UI。
- 动态 Slot 另存原始 Inspector 列表下标。这样即使以后删除一个配置、留下空引用，界面仍会把被点击的 Slot 映射回正确的角色和武器稳定 ID。
- Unity ECS Source Generator 不允许静态方法使用 `SystemAPI`。将 `ResolveLocalCharacterId` 和 `ResolveLocalWeaponId` 改为 `PlayerSpawnSystem` 实例方法后，查询字段会正确绑定到系统实例，功能逻辑不变。
- 选择场景里的普通成员没有开始按钮，因此 `G2C_RoomStateMessageHandler` 在收到 `Playing` 广播时把状态交给当前选择面板，确保双方都进入 GameScene。
- `PlayerAuthoring.CharacterId` 写入 `Player.prefab` 与 `PlayerTwo.prefab`。角色 ID 是协议契约，不能使用 UI 列表下标：列表排序是本地表现配置，可能在不同客户端版本中变化。
- `PlayerPrefabLoadSystem` 为每个候选预制体创建一个 Unity.Entities `RequestEntityPrefabLoaded` 请求，并将完成后的 `PrefabRoot` 记录到 `PlayerPrefabLoadState` Buffer。`PlayerSpawnSystem` 从本地成员快照查角色和武器；`NetworkRemotePlayerSpawnSystem` 从远端成员快照查角色。两者共用同一个 `CharacterId -> PrefabRoot` 映射。
- 远端玩家依旧移除 `PlayerTag`，因此即使预制体有默认武器组件，也不会在本客户端运行本地攻击系统；本轮只把远端角色外观接入选择结果。

验证：

- 服务端协议与 Handler 在本轮前已构建：`Entity`、`Hotfix` 编译成功。`Main` 的完整构建仍需用户停止正在运行的服务端后执行，因为运行中的 DLL 会被 Windows 锁定。
- 本轮没有启动或停止服务端。
- 需要在 Unity 进行双客户端验收：大厅准备 -> 选择场景 -> 成员准备 -> 房主开局，并确认两个客户端的本地/远端角色外观和本地初始武器均与选择一致。

验收结果：

- Unity 双客户端已验证通过：大厅全员准备后正确进入角色选择场景；成员未准备时房主开始请求被服务端拒绝；成员准备后房主成功开始；双方进入 `GameScene` 后本地和远端角色外观与选择一致，本地初始武器与选择一致。
- 当前仍未完成远端武器的表现映射。下一步使用已经广播的 `WeaponId` 创建远端武器显示，但继续保持远端玩家不带 `PlayerTag`，避免远端客户端执行本地攻击输入和伤害逻辑。

## 2026-08-25 - V1网络怪物模块与选择流程阶段性瘦身

本轮目标：在怪物生成、同步、插值、命中和死亡闭环已经验收通过，且角色/武器选择联机流程已经验收通过后，减少前期持续加法带来的重复代码，同时不改变行为。

客户端改动：

- `NetworkEnemySpawnSystem` 的主更新流程现在只表达四步：读取网络快照、构建当前 EnemyId 集合、清理过期实体、应用当前快照。
- 原来混在一个方法里的组件操作被拆成 `BuildSnapshotIds`、`CleanupObsoleteEnemies`、`ApplySnapshot`、`UpdateExistingEnemy`、`SetHealth`、`CreateInterpolation`、`CreateRemoteEnemy` 和 `ConfigureKinematicPhysics`。这些方法没有改变组件类型和操作顺序，只减少嵌套和重复初始化。
- `NetworkEnemyHitSender` 复用 `HashSet<long>`，避免每个非空命中 Buffer 都创建一次临时集合。发送仍然只包含 EnemyId，服务端仍然决定距离、伤害和死亡。

服务端改动：

- `EnemyConstants.TickIntervalSeconds` 统一固定 Tick 的秒数换算，`EnemySimulationRunner` 的生成计时和移动步长使用同一配置值。
- `EnemySnapshotBroadcastHelper.CreateState` 集中 Enemy 实体到协议快照状态的复制，保留每个 Session 独立消息以及 `try/finally Dispose`。
- 没有把 Enemy 模块移回 Room 模块；房间只保存每局 Enemy 集合，EnemySimulationRunner 仍是独立领域循环。

约束与验证：

- 未启动或停止服务端，未修改 `.proto` 和生成协议文件。
- `Server/Entity/Entity.csproj` 构建通过：0 警告、0 错误。
- `Server/Hotfix/Hotfix.csproj` 构建通过：0 警告、0 错误。
- Unity 客户端需要由 Unity Editor 重新导入并编译；本轮未代替用户启动 Unity 或服务端。

教学文档：

- 新增 `Doc/NetworkLoadoutGuide.html`，逐步展示 Waiting → Selecting → Playing、选择 RPC/准备消息、服务端 Session 身份校验、RoomState 广播、场景管理和 ECS 玩家生成；文档末尾嵌入相关完整源码。
- 新增 `Doc/NetworkEnemyGuide.html`，逐步展示服务端 Enemy Entity、固定 Tick、每房间独立波次、完整快照、纯值复制、ECS Bridge、远端敌人创建/清理、插值、武器命中意图、权威扣血和死亡同步；文档末尾嵌入相关完整源码。
- 文档特别说明了“服务端权威”和“客户端表现”的区别，以及为什么 Fantasy 对象池消息不能直接持有到 ECS 中。

## 2026-08-25 - V1网络怪物可读性瘦身第二轮

本轮按照“逻辑正确就不重写，重点去掉冗余表达和交错”的要求推进。

改动：

- 删除 `NetworkEnemyPositionSyncSystem` 的空 `OnCreate`。该系统没有单例依赖，Unity ECS 查询为空时本身就不会产生工作，因此这个方法没有意义。
- `NetworkEnemySpawnSystem.BuildSnapshotIds` 和 `TryFindPrefab` 改为直接遍历元素，去掉无意义的 `index` 变量和重复的 `buffer[index]`/`registry[index]` 访问，使流程更接近“读取每一项并处理”。
- 保留快照系统当前的方法边界。`CleanupObsoleteEnemies`、`UpdateExistingEnemy`、`CreateRemoteEnemy` 等方法虽然增加了方法数量，但每个方法只有一个明确职责；强行重新合并会让 `OnUpdate` 再次出现大段嵌套逻辑，不属于优化。
- 尝试移除命中 Handler 和快照 Handler 的 `async/await FTask.CompletedTask`。编译发现 Fantasy 的 `CompletedTask` 类型不是 `FTask`，不能直接返回；已恢复原实现，说明框架适配代码不能仅按普通 C# 的行数优化。

验证：

- `Server/Entity/Entity.csproj`：0 警告、0 错误。
- `Server/Hotfix/Hotfix.csproj`：0 警告、0 错误。
- 未启动或停止服务端，未修改协议和生成文件。
- Unity Editor 尚未由本轮自动启动，需重新导入脚本后进行客户端回归测试。

## 2026-08-26 - V1远端玩家武器表现同步

目标：让客户端能看到远端玩家在角色选择阶段确认的初始武器，同时保持远端玩家不能在本地执行攻击逻辑。

实现：

- 新增 `FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs`，职责独立于远端玩家生成系统。
- `NetworkRemotePlayerSpawnSystem` 创建远端玩家时添加 `NetworkRemoteWeaponDisplay`，保存服务端快照中的 `WeaponId` 和待创建的本地 ECS 显示实体。
- 显示系统从 `PlayerWeaponOption` Buffer 按稳定 `WeaponId` 找到已经烘焙的武器预制体，实例化后移除 `StraightBulletData`、`CircleBulletData`、`CircleBulletOrbit`、`AreaBulletData`、`DestroyEntityFlag` 和 Physics 组件。
- 显示实体通过 `Parent` 跟随远端玩家，并加入远端玩家的 `LinkedEntityGroup`。它只保留模型和 Transform，不会被带有 `PlayerTag` 的武器系统查询。
- 当前直线、环绕、领域武器使用统一显示入口；领域显示在脚底附近，环绕显示在角色上方，直线显示在角色前方。后续可以根据实际美术预制体调整偏移，不影响网络协议。

边界：

- 服务端仍只广播 `WeaponId`，不读取 Unity 资源。
- 本地玩家仍由 `PlayerSpawnSystem` 应用武器运行时组件；远端玩家只生成显示实体。
- 未修改 `.proto` 或生成代码，也没有启动/停止服务端。

验证：

- Unity 客户端无法通过命令行构建，因为 Unity 自动生成的 `Temp/obj/Assembly-CSharp/project.assets.json` 当前不存在；需要由 Unity Editor 导入并编译。
- 服务端逻辑未改变，后续重点测试双客户端不同武器选择、远端显示、远端不攻击以及断线清理。

## 2026-08-25 - 修复 NetworkEnemySpawnSystem 的 SGSG0002

问题：

- Unity ECS Source Generator 报告 `CleanupObsoleteEnemies` 使用 `SystemAPI.Query`，但方法参数中没有 `ref SystemState`，因此无法绑定 ECS 查询依赖和句柄更新。

修复：

- 从 `OnUpdate(ref SystemState state)` 调用 `CleanupObsoleteEnemies(ref state, ...)`。
- 辅助方法增加 `ref SystemState` 参数；没有改变快照 ID 集合、RoomId 校验、旧实体清理或 LinkedEntityGroup 销毁逻辑。

这是 Unity ECS 的生成器约束：只要辅助方法内部直接使用 `SystemAPI`，就必须让生成器能够取得当前系统的 `SystemState`。

## 2026-08-26 - 重建 NetworkLoadoutGuide 逐行执行版

用户反馈原有 `NetworkLoadoutGuide.html` 虽然包含源码摘要和部分完整源码，但没有把“从哪一个文件的哪一行跳到哪一行”讲清楚。此次只优化学习文档，不改变运行时代码、协议或服务端逻辑。

改动：

- 新增 `Doc/GenerateNetworkLoadoutGuide.ps1` 作为文档生成器，从当前工作区读取 21 个实际参与流程的客户端、协议和服务端文件。
- 重建 `Doc/NetworkLoadoutGuide.html`，源码每行带真实行号和 HTML 锚点；正文的 93 个流程引用都可以点击跳到对应代码行。
- 按真实执行顺序展开：UI 动态 Slot、稳定 CharacterId/WeaponId、单机跨场景缓存、Waiting -> Selecting -> Playing、选择 RPC、准备消息、房主开始、Session 反查 RoomPlayer、白名单校验、RoomState 广播、NetworkManager 纯值快照、ECS Baker/异步预制体加载、本地/远端实体生成和远端武器纯显示。
- 每个完整源码文件增加“作用”和“阅读时要问”，并补充输入/输出、不负责的边界、常见误解以及服务端/客户端验收日志对照。

验证：

- HTML 生成成功，文件大小约 845 KB。
- 静态检查通过：21 个完整源码折叠区、4138 个行号锚点、93 个代码引用，引用目标不存在数量为 0。
- 本轮没有启动或停止服务端，没有修改 `.proto` 或任何生成协议代码。

## 2026-08-26 - 修复远端武器显示的 ECB 延迟实体异常

问题：

- `NetworkRemoteWeaponDisplaySystem` 使用 `EntityCommandBuffer.Instantiate` 创建显示武器后，立即把返回的 Entity 保存到 `NetworkRemoteWeaponDisplay.WeaponEntity`。
- ECB 返回的是尚未回放的延迟实体，Index 为 -1；下一帧在 `EntityManager.Exists` 中验证它会触发 `ArgumentException: All entities created using EntityCommandBuffer.CreateEntity must be realized via playback()`。

修复：

- 查询阶段只收集待创建项；离开 `SystemAPI.Query` 后使用 `EntityManager.Instantiate` 立即得到真实 Entity。其余组件移除、Parent 设置、远端状态写入和 LinkedEntityGroup 生命周期操作仍通过 ECB 在本帧末回放，避免在查询遍历期间发生结构变化。
- 新增 `IsExistingEntity`，先检查 `Entity.Index >= 0` 再调用 `EntityManager.Exists`，兼容旧运行状态中可能遗留的延迟 Entity。
- 重新生成 `Doc/NetworkLoadoutGuide.html`，使其中远端武器源码和行号引用与修复后版本一致。

验证：

- 静态确认远端武器系统不再使用 `ecb.Instantiate` 保存显示实体。
- 未启动或停止服务端，未修改协议和生成代码。
- 需要用户在 Unity Editor 重新编译并验证双客户端不同武器显示、无异常刷屏、远端武器不攻击以及断线清理。

## 2026-08-26 - 对齐单机武器生成的远端显示

问题：

- 双客户端本地武器显示正常，但远端武器没有按另一端的选择表现出来。
- 单机环绕武器不是一个静态实体，而是由 `CircleBulletWeaponSystem` 按 `OrbitCount` 创建多个实体，再由 `CircleBulletOrbitSystem` 每帧更新轨道位置；旧的远端显示只创建一个实体并移除了环绕状态，因此表现与单机逻辑不一致。

修复：

- `NetworkRemoteWeaponDisplaySystem` 现在按 `PlayerWeaponOption.Type` 创建显示实体：直线/领域为一个，环绕按 `OrbitCount` 创建多个。
- 环绕显示实体保留 `CircleBulletData` 和 `CircleBulletOrbit`，因此可以复用既有轨道更新；同时移除 `PhysicsCollider`、`PhysicsMass`、`PhysicsVelocity`，不会触发远端敌人伤害。
- 直线和领域显示实体使用 `Parent` 跟随远端玩家；环绕实体使用世界坐标由轨道系统更新，避免 Parent 与世界坐标重复叠加。
- 新增 `NetworkRemoteWeaponDisplayEntity` Buffer 记录一把武器的全部显示实体，替换武器和清理远端玩家时统一销毁。
- 结构变化均发生在 ECS 查询结束后，并避免在持有 DynamicBuffer 时进行实体结构变化，减少实体句柄失效风险。

验证：

- 未启动或停止服务端，未修改 `.proto` 和生成协议代码。
- 先补生成缺失的 `Temp/obj/Assembly-CSharp/project.assets.json`，再执行 `dotnet build Assembly-CSharp.csproj --no-restore`；Assembly-CSharp 编译通过，0 个错误，只有项目原有的 UniTask 分析器警告。
- 待 Unity 双客户端重新验证不同武器的远端显示、环绕跟随、远端不攻击和断线清理。

## 2026-08-26 - 重建 NetworkEnemyGuide 逐行执行版

用户要求网络怪物文档和角色/武器选择文档保持同样的详细程度。此次只更新教学文档，不改变怪物运行时逻辑、协议或服务端行为。

改动：

- 新增 `Doc/GenerateNetworkEnemyGuide.ps1`，从当前工作区读取 30 个参与网络怪物生命周期的客户端、ECS、协议和服务端文件。
- 重建 `Doc/NetworkEnemyGuide.html`，按“房主进入 Playing -> 服务端 Timer -> 每房间固定 Tick -> Enemy Entity -> 完整快照 -> 客户端 Handler -> NetworkManager 纯值 -> ECS Bridge -> 远端实体 -> 插值 -> 命中意图 -> 服务端验证/扣血/死亡 -> 下一份快照清理”逐步展开。
- 正文提供 105 个可点击的文件/行号引用；完整源码每行带真实行号和锚点，包含最近的 `NetworkEnemySpawnSystem` 修复和远端武器 ECS 生命周期说明。
- 补充单机刷怪停用边界、多个房间的 Tick 隔离、远程敌人保持距离、服务端近似碰撞、完整快照删除语义、Job 与 Fantasy Session 的适配边界，以及日志验收表。

验证：

- HTML 生成成功，文件大小约 958 KB。
- 静态检查通过：30 个完整源码折叠区、4842 个行号锚点、105 个流程引用，引用目标不存在数量为 0。
- 未启动或停止服务端，没有修改 `.proto` 或生成协议代码。

## 2026-08-26 - 修复远端环绕与直线武器表现

问题：

- 远端环绕武器实体能够创建，但不跟随玩家也不旋转。
- 远端直线武器显示成一个停在玩家面前的红色子弹，不会像本地子弹一样飞向敌人。

原因：

- 旧远端环绕实体复用了 `CircleBulletOrbitSystem`。这个单机系统通过 `CircleBulletOrbit.Owner` 查找拥有者的 `CircleBulletWeapon`，而远端玩家为了不执行本地攻击逻辑并没有这个组件，所以 Orbit Job 直接跳过。
- 本地 `StraightBulletWeaponSystem` 只有在冷却结束且找到敌人时才实例化 `BulletPrefab`。它不是玩家身上的常驻模型；之前将它作为远端静态显示，无法产生真实飞行。

改动：

- 在 `NetworkRemoteWeaponDisplaySystem.cs` 中新增 `NetworkRemoteCircleWeaponDisplay` 和 `NetworkRemoteCircleWeaponDisplaySystem`。它保存拥有者、旋转速度、环绕距离和当前角度，每帧直接读取远端玩家的 `LocalTransform`，独立更新环绕实体的位置和旋转，不依赖本地攻击组件。
- 环绕显示实体移除 `CircleBulletData`、`CircleBulletOrbit` 和物理组件，只保留模型与网络视觉状态，因此不会被单机环绕攻击系统或物理命中逻辑处理。
- 直线武器在远端只写入已确认的 `WeaponId`，清空显示实体，不再创建常驻 `BulletPrefab`。这样选择同步仍然正确，但不会制造错误的固定子弹。
- 领域武器的 Parent 跟随显示保持不变。

网络边界：

- `WeaponId` 只能描述“玩家选择了哪把武器”，不能描述“何时开火、向哪里开火、子弹当前在哪里”。远端直线子弹需要后续新增服务端权威攻击事件或子弹快照；该功能不应通过客户端自行猜测。

验证：

- `dotnet build Assembly-CSharp.csproj --no-restore` 通过，0 警告、0 错误。
- 未启动或停止服务端，未修改 `.proto` 和生成协议代码。
- 待 Unity 双客户端测试：环绕武器跟随/旋转、领域武器跟随、直线远端不再出现固定红色子弹。

## 2026-08-26 - V1直线武器远端开火事件同步

用户反馈：右侧客户端的本地玩家使用直线武器时，左侧客户端看不到远端子弹。此前为了移除错误的固定红色子弹，远端直线武器只记录了 `WeaponId`，但还没有同步“何时开火、向哪里发射”。

实现链路：

- `OuterMessage.proto` 新增 `C2G_WeaponFireMessage` 和 `G2C_WeaponFireMessage`，并通过 Fantasy Protocol Export Tool 重新导出客户端和服务端代码。
- `StraightBulletWeaponSystem` 在真正实例化本地子弹后，把稳定 `WeaponId` 和实际归一化发射方向写入 `NetworkWeaponFireIntent` Buffer；本地子弹仍按原逻辑立即显示和移动。
- `NetworkWeaponFireSender` 在主线程读取该 Buffer，通过生成的 `Session.C2G_WeaponFireMessage(...)` 发给服务端。它不直接访问 ECS Job，也不负责伤害。
- 服务端 `C2G_WeaponFireMessageHandler` 从当前 Session 反查 `RoomPlayer`，只接受服务端已确认的直线武器，限制同一服务端 Tick 的重复开火包，并将客户端方向归一化。
- `WeaponFireBroadcastHelper` 对房间每个有效 Session 创建独立对象池消息；广播位置使用服务端 `RoomPlayer.PositionX/Y/Z`，不信任客户端坐标。
- 客户端 `G2C_WeaponFireMessageHandler` 丢弃旧 Session、旧 Room 和本地自己的事件；远端事件先复制为 `NetworkWeaponFireSnapshot`，不在网络线程直接访问 ECS。
- `FantasyNetworkEcsBridge` 将一次性事件追加到 `NetworkRemoteWeaponFire` Buffer。`NetworkRemoteWeaponFireDisplaySystem` 在 ECS 主线程按 `WeaponId` 找到本地已烘焙子弹预制体，生成无碰撞视觉子弹，设置服务端位置和方向后复用 `MoveBulletSystem` 飞行。
- `NetworkRemoteStraightBulletLifetimeSystem` 为视觉子弹设置 5 秒生命周期，防止远端子弹没有碰撞销毁条件而永久存在。

安全边界：

- 服务端只广播开火表现事件，不把子弹 Entity 或 Unity 资源传过网络。
- 远端视觉子弹移除 `PhysicsCollider`、`PhysicsMass`、`PhysicsVelocity` 和 `DestroyEntityFlag`，因此不会在本地重复触发攻击或扣血。
- 现有 `NetworkEnemyHitSender` 和 `C2G_EnemyHitMessageHandler` 仍是命中与伤害链路；本次只补齐“看见子弹”，没有把客户端伤害变成权威结果。

验证：

- `Assembly-CSharp.csproj` 构建通过：0 警告、0 错误。
- `Server/Entity/Entity.csproj` 构建通过：0 警告、0 错误。
- `Server/Hotfix/Hotfix.csproj` 构建通过：0 警告、0 错误。
- 未启动或停止服务端；需要 Unity 双客户端进入正式 GameScene 后确认右侧 B 开火时左侧出现同方向飞行的远端子弹，并确认服务端没有因远端视觉子弹产生重复命中日志。

## 2026-08-26 - 修复远端开火 Buffer 失效与领域显示比例

用户反馈远端直线武器变成红色激光，并出现 `ObjectDisposedException: BufferTypeHandle<NetworkRemoteWeaponFire> ... invalidated by a structural change`；远端领域武器也比本地小且位置偏低。

原因：

- `NetworkRemoteWeaponFireDisplaySystem` 先缓存 `DynamicBuffer<NetworkRemoteWeaponFire>`，随后调用 `EntityManager.Instantiate` 和组件增删。ECS 结构变化会使旧 Buffer 句柄失效，之后的 `RemoveAt` 既会抛异常，也无法消费事件。
- 事件没有被消费时，同一个开火事件会在下一帧再次实例化，短时间内大量重叠子弹就表现成一条红色激光。
- 远端领域显示只设置了默认缩放 1，且使用了与单机不同的 `y=-1.02`；单机实际使用武器 `AttackRange` 缩放和 `y=-0.5` 的本地位置。

修复：

- 将开火事件和 `PlayerWeaponOption` Buffer 复制到 `NativeList`，先清空事件 Buffer，再进行所有实体实例化和组件修改。
- 处理结束后重新获取事件 Buffer，只把尚未解析武器配置的事件写回；不会跨结构变化继续使用旧 DynamicBuffer。
- 远端领域使用 `PlayerWeaponOption.AttackRange` 写入 `LocalTransform.Scale`，本地位置与 `AreaBulletWeaponSystem` 对齐为 `(0,-0.5,0)`；领域显示仍移除攻击、碰撞和销毁组件，只有表现职责。
- 不修改 `.proto` 和生成代码，不启动服务端。

验证：

- `dotnet build Assembly-CSharp.csproj --no-restore` 通过，0 警告、0 错误。
- 待 Unity 双客户端验证领域大小、直线子弹间隔发射以及 Console 异常是否消失。

## 2026-08-26 - 远端视觉子弹命中后清理

用户补充：远端直线子弹虽然不应该重复造成伤害，但表现上也必须在碰到敌人后消失，不能穿透敌人继续飞行。

实现：

- 新增 `NetworkRemoteStraightBulletHitSystem`，位于 `FantasyNetScripts/Combat/NetworkWeaponFire.cs`。
- 远端子弹仍然不添加 `PhysicsCollider`，因此不会进入本地 `BulletAttackSystem`，不会修改本地敌人生命，也不会发送 `NetworkEnemyHitIntent`。
- 子弹移动后，网络系统使用 `PhysicsWorldSingleton.OverlapSphere` 查询附近物理碰撞体；只有命中带 `EnemyTag` 或 `NetworkEnemyTag` 的实体时，才通过 ECB 销毁远端视觉子弹。
- `NetworkRemoteStraightBulletLifetimeSystem` 仍保留 5 秒兜底清理，避免子弹因敌人离开范围或物理世界暂不可用而永久存在。

验证：

- `dotnet build Assembly-CSharp.csproj --no-restore` 通过，0 警告、0 错误。
- 未启动或停止服务端，未修改协议和生成代码。
- 待 Unity 双客户端确认远端子弹碰到本地/网络敌人后消失，同时服务端伤害日志不增加重复记录。

## 2026-08-26 - 网络武器表现代码整理

本次只整理客户端网络武器表现模块，不改变已经验收通过的领域、环绕、直线子弹、远端命中消失和服务端权威伤害行为。

整理内容：

- 在 `Assets/Scripts/FantasyNetScripts/Combat/NetworkWeaponFire.cs` 中加入 `NetworkWeaponEcsUtility`，统一三个重复的基础操作：安全判断实体存在、存在时移除组件、存在时覆盖否则添加组件。
- `NetworkRemoteWeaponDisplaySystem` 的远端武器创建现在通过共用工具设置 `NetworkRemoteCircleWeaponDisplay` 和 `Parent`，不再各自写一套 `HasComponent -> Set/Add` 分支。
- 远端常驻显示实体的物理/攻击组件清理集中到 `RemoveDisplayComponents`；远端直线子弹的组件清理集中到 `RemoveBulletComponents`，调用点更短且清单仍然显式可读。
- 删除 `G2C_WeaponFireMessageHandler` 中没有使用的 `UnityEngine` 引用。

刻意保留的逻辑：

- 开火事件仍然先复制、清空 Buffer，再实例化；不会重新引入 DynamicBuffer 结构变化异常。
- 领域仍使用 `AttackRange` 缩放，环绕仍由网络专用旋转系统更新，直线子弹仍由服务端事件驱动并在敌人附近只销毁显示实体。
- 没有修改 `.proto`、生成协议代码、服务端 Handler 或伤害判定链路。

验证：

- `dotnet build Assembly-CSharp.csproj --no-restore` 通过，0 警告、0 错误。
- 未启动或停止服务端；待 Unity 双客户端回归三种武器表现与远端子弹命中消失。

## 2026-08-26 - 新增网络武器表现逐步执行教程

用户需要一份面向网络游戏初学者的可操作教程，能够沿着真实代码的执行顺序理解“远端武器为什么能显示”。本次只新增学习文档和生成器，不改变客户端或服务端运行时代码。

教程内容按以下顺序展开：

1. 先说明网络传输的是稳定 `WeaponId` 和开火事件，不传 Unity Prefab、ScriptableObject 或 ECS Entity。
2. 展示 `PlayerSpawnAuthoring` Baker 如何把武器 SO 转成 `PlayerWeaponOption` ECS Buffer。
3. 展示本地直线武器即时生成子弹，并写入 `NetworkWeaponFireIntent`。
4. 展示主线程发送器如何读取 Buffer 并调用生成的 Fantasy Session 方法。
5. 展示 `.proto` 中的 C2G 请求和 G2C 广播，以及协议导出约束。
6. 展示服务端如何从 Session 反查 `RoomPlayer`、校验武器/房间/Tick/方向，再使用服务端位置广播。
7. 展示客户端如何过滤自己的广播和过期房间消息。
8. 展示 `FantasyNetworkManager` 如何把对象池消息复制成普通纯值快照。
9. 展示 `FantasyNetworkEcsBridge` 如何把托管网络数据写入 ECS Buffer。
10. 展示远端玩家实体和远端武器显示职责的拆分。
11. 展示 `WeaponId -> PlayerWeaponOption -> Prefab Entity` 的本地映射。
12. 展示远端显示实体移除攻击、碰撞和销毁组件的安全边界。
13. 展示 Circle 环绕实体的数量、角度、跟随和旋转。
14. 展示 Area 领域实体的 Parent、位置偏移和 `AttackRange` 缩放。
15. 展示远端 Straight 子弹如何先消费事件 Buffer，再跨结构变化实例化视觉实体。
16. 展示远端子弹移动、命中敌人后只销毁视觉实体，以及 5 秒兜底清理。
17. 展示 `LinkedEntityGroup` 如何绑定武器与远端玩家的生命周期。
18. 用一发直线子弹回放完整链路，帮助初学者复述每个边界。

交互页面：`Doc/NetworkWeaponSyncGuide.html`。

页面提供左侧步骤导航、上一/下一阶段、进度条、键盘左右键、步骤理解标记和底部完整源码折叠区。每个步骤包含解释、设计原因、思考题、边界提示、真实文件行号和高亮代码；底部共内嵌 16 个当前源码文件，避免教程只剩下摘要代码。

生成器：`Doc/GenerateNetworkWeaponSyncGuide.ps1`。生成器从工作区实时读取源码并重新计算行号，使用 PowerShell 7 执行：

`pwsh -NoProfile -File Doc/GenerateNetworkWeaponSyncGuide.ps1`

本次生成结果：19 个步骤、16 个完整源码文件、4,885 行带行号代码。验证页面已包含步骤导航、代码高亮、完整源码、进度保存和键盘导航。

## 2026-08-26 - 本地玩家死亡时武器表现同步

用户反馈：联机远端玩家死亡时，玩家和武器已经一起隐藏；但本地玩家死亡时，玩家模型会消失，领域武器和环绕武器仍然留在场景中。

原因是本地常驻武器不是玩家 `LinkedEntityGroup` 的必然子实体：

- 环绕武器由 `CircleBulletWeaponSystem` 独立实例化，并通过 `CircleBulletWeaponOrbitReference` 保存在玩家身上。
- 领域武器由 `AreaBulletWeaponSystem` 独立实例化，并通过 `AreaBulletWeaponReference.AreaEntity` 保存引用。
- 直线子弹发射后也是独立实体，通过 `StraightBulletData.Owner` 记录发射者。

因此只递归玩家根实体和层级子实体，无法覆盖这三类武器表现。

本次修改集中在 `Assets/Scripts/FantasyNetScripts/Player/NetworkPlayerHealthSyncSystem.cs`：

1. 玩家进入死亡快照时，`SetWeaponVisuals(..., false, ...)` 读取环绕/领域引用，递归添加 `DisableRendering`，隐藏常驻武器但不销毁实体。
2. 玩家收到复活快照时，`SetWeaponVisuals(..., true, ...)` 移除武器实体的 `DisableRendering`，让武器重新显示并继续由原有系统跟随/旋转。
3. 死亡时 `DestroyOwnedBullets` 查询 `StraightBulletData`，只销毁 `Owner == 本地玩家实体` 的飞行子弹，避免死亡前排队的子弹继续存在。
4. 远端视觉子弹的 `Owner` 是 `Entity.Null`，所以不会被本地玩家死亡清理逻辑误删。

这里选择“隐藏常驻武器、销毁飞行子弹”是因为两者生命周期不同：领域/环绕武器属于玩家当前装备，复活后应复用；直线子弹是一次性攻击实体，死亡后继续飞行没有游戏意义。

验证：`dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal` 通过，0 错误。尚未启动服务端；待 Unity 验收本地领域、环绕、直线武器的死亡隐藏和复活恢复，并确认单机模式不受影响。

## 2026-08-26 - 远程敌人投射物插值修复

用户反馈：远程敌人子弹已经能够创建和命中玩家，但飞行画面仍然一顿一顿。

原因不是缺少 Lerp，而是 `NetworkEnemyProjectileDisplaySystem` 每个 ECS 帧都会读取同一份 `NetworkEnemyProjectileState` Buffer，并调用 `UpdateExisting`。原逻辑每次都会把 `ElapsedSeconds` 重置为 0，所以服务端同一个 Tick 的快照在 10Hz 之外被反复重新开始，插值无法连续推进。

本次修复：

- `NetworkEnemyProjectileDisplay` 增加 `TargetServerTick`。
- `UpdateExisting` 在 `display.TargetServerTick >= serverTick` 时直接返回，同一个快照只应用一次。
- 新快照到达时，从实体当前 `LocalTransform.Position` 作为插值起点，而不是从上一份目标位置开始，避免网络快照到达时产生视觉回跳。
- 插值系统继续在每个客户端 ECS 帧推进 `ElapsedSeconds`，在服务端 10Hz 快照之间持续 Lerp；速度仍用于保持子弹朝向。

这和 `NetworkEnemySpawnSystem` 已有的 `TargetServerTick` 保护是一致的：网络快照系统负责更新目标，插值系统负责每帧表现，不能让两者在同一帧职责重叠。

验证：`Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。未启动或停止服务端。待 Unity 验收远程敌人和 Boss 子弹的连续飞行及命中/超时清理。

## 2026-08-26 - 远程敌人投射物显示编译修复

Unity 报错 `CS0246: SceneSystemGroup could not be found`。`SceneSystemGroup` 定义在 `Unity.Scenes` 命名空间中，而新增的 Enemy 投射物显示系统缺少对应 using。

已在 `Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyProjectileDisplaySystem.cs` 增加 `using Unity.Scenes;`。这是命名空间引用修复，不改变投射物同步逻辑。`Assembly-CSharp.csproj` 重新构建通过，0 警告、0 错误。

## 2026-08-26 - 远程敌人投射物显示同步

用户反馈：远程敌人的服务端攻击逻辑正常，玩家会被子弹命中并扣血，但客户端看不到远程敌人子弹飞行。

原因：服务端 `EnemyAttackSimulation` 创建并模拟的是 `EnemyProjectile` Entity，`EnemySnapshotBroadcastHelper` 原先只发送 `Enemies`，没有发送 `room.EnemyProjectiles`。客户端没有投射物的网络数据来源，因此无法创建显示实体；玩家受伤仍然正常，是因为伤害完全在服务端 `SimulateProjectiles` 中结算。

本次按 Enemy 模块分层补齐：

1. 协议层：在 `G2C_EnemySnapshotMessage` 增加 `repeated EnemyProjectileState Projectiles`，新增 `ProjectileId`、`SourceEnemyId`、位置和水平速度字段。修改 `.proto` 后运行 `ECSSurvioursServer/Tools/ProtocolExportTool`，未手工修改生成文件。
2. 服务端 Enemy 模块：`EnemySnapshotBroadcastHelper` 把当前仍存在的投射物复制到每个房间成员的敌人快照。投射物命中、目标死亡或生命周期结束后从服务端字典移除，下一份快照自然不再包含它。
3. 客户端网络层：`FantasyNetworkManager` 保存 `NetworkEnemyProjectileSnapshot`；`FantasyNetworkEcsBridge` 将其复制到网络状态实体的 `NetworkEnemyProjectileState` Buffer。
4. 客户端 Enemy 模块：新增 `NetworkEnemyProjectileDisplaySystem.cs`。它根据 `SourceEnemyId` 找到远端敌人类型，再从已烘焙的敌人预制体注册表中取得 `RangedEnemyData.BulletPrefab` 或 `BossOneData.BulletPrefab`，创建一枚本地纯显示实体。
5. 显示实体会移除 `YuanChengEnemyBulletData`、`YuanChengEnemyBulletLifetime`、`DestroyEntityFlag` 和 Physics 组件，因此不会执行本地伤害、不会重复命中玩家，也不会被单机子弹系统管理。它只保存 `NetworkEnemyProjectileDisplay`，在服务端两份快照之间插值。
6. 当前快照中不存在的 `ProjectileId` 会被 `NetworkEnemyProjectileDisplaySystem` 销毁，覆盖服务端命中后移除、目标死亡清理和超时清理。

为什么复用敌人快照而不是另建一条消息：敌人本体和敌人投射物都由 Enemy 固定 Tick 产生，放进同一份完整快照可以保证同一个 ServerTick 的位置、攻击和投射物状态一致，也自然支持多房间隔离；同时没有把投射物伤害权交给客户端。

验证：`dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore` 与 `dotnet build Assembly-CSharp.csproj --no-restore` 均通过，0 错误。未启动或停止服务端。待 Unity 双客户端验证远程敌人子弹和 Boss 弹幕的创建、移动、命中后消失。

## 2026-08-26 - 网络战斗与玩家生命周期逐行教程

用户要求把“玩家武器造成敌人伤害、敌人攻击玩家、玩家死亡/复活、远端玩家移除、本地玩家移除和武器消失/恢复”整理成适合网络开发初学者的完整教程。

本次新增：

- `Doc/GenerateNetworkCombatLifecycleGuide.ps1`：教程生成器。它从当前工作区实时读取源码，不手写复制代码，因此源码改动后重新运行即可更新行号。
- `Doc/NetworkCombatLifecycleGuide.html`：17 个交互步骤，覆盖两条主链路：
  - 玩家武器命中敌人：本地武器 -> `NetworkEnemyHitIntent` -> `NetworkEnemyHitSender` -> `C2G_EnemyHitMessageHandler` -> 服务端校验/扣血/敌人移除 -> 敌人快照清理客户端实体。
  - 敌人攻击玩家：服务端 `EnemyTargeting` -> `EnemyAttackSimulation` -> `RoomPlayer.CurrentHp/IsDead` -> `G2C_PlayerSnapshotMessage` -> `FantasyNetworkManager` -> `FantasyNetworkEcsBridge` -> `NetworkPlayerHealthSyncSystem`。
- 页面专门解释了三种“消失”不是同一件事：敌人死亡从服务端集合删除；玩家死亡保留实体但隐藏渲染；玩家断线/离开成员快照后远端系统才销毁实体。
- 页面专门解释本地武器死亡处理：领域/环绕实体通过玩家引用隐藏并在复活时恢复，玩家拥有的直线飞行子弹直接清理；远端视觉子弹 `Owner=Entity.Null`，不会被误删。
- 页面底部提供 20 个真实参与文件的完整源码，步骤代码带真实行号和高亮，支持左侧导航、上一/下一步、键盘方向键和理解标记。

生成命令：

`pwsh -NoProfile -File Doc/GenerateNetworkCombatLifecycleGuide.ps1`

生成结果：17 steps、20 complete source files，HTML 文件约 1 MB。此次只新增教程和开发文档，没有启动或停止服务端，也没有修改协议或业务代码。

## 2026-08-26 - 初始武器伤害迁移到服务端权威目录

用户确认需要让不同初始武器对网络敌人造成不同伤害。本次把“命中目标”和“伤害数值”明确分成两件事：客户端提交 `EnemyId + WeaponId`，服务端验证武器身份并自行查询伤害，客户端从不提交 `Damage`。

客户端链路：

- `NetworkEnemyHitIntent` 增加 `FixedString64Bytes WeaponId`。
- `AreaBulletWeapon`、`CircleBulletWeapon` 和 `StraightBulletData` 保存当前武器稳定 ID。
- 三种武器检测到 `NetworkEnemyTag` 后，把 `EnemyId` 与对应武器 ID 写入同一个命中意图 Buffer。
- `NetworkEnemyHitSender` 去重目标并调用协议生成的 `Session.C2G_EnemyHitMessage(enemyId, weaponId)`。

协议链路：

- `OuterMessage.proto` 的 `C2G_EnemyHitMessage` 保留 `EnemyId=1`，新增 `WeaponId=2`。
- 已运行 `Tools/ProtocolExportTool/Run.bat` 对应的导出命令，客户端和服务端生成文件均已更新；生成文件没有手工编辑。

服务端链路：

- `LoadoutCatalog.GetAttackDamage` 保存当前 V1 初始武器目录：`StraightBulletWeapon=50`、`CircleBulletWeapon=50`、`AreaBulletWeapon=100`。
- `C2G_EnemyHitMessageHandler` 先验证房间状态、目标归属和 `message.WeaponId == player.WeaponId`，再调用服务端目录查询伤害。
- 武器 ID 不一致、未知或伤害为零时拒绝命中；服务端日志记录 `WeaponId`、`Damage` 和命中后的 HP。
- 删除 `EnemyConstants.HitDamage` 固定 10 点常量，避免服务端继续存在旧的统一伤害入口。

安全边界：客户端发送的 `WeaponId` 只是声明，不能改变服务端保存的当前武器，也不能发送伤害值。服务端目录才是最终伤害来源；后续武器升级应继续扩展 `RoomPlayer` 的服务端武器状态或服务端升级目录，而不是直接采用客户端 ECS 数值。

验证：

- `Hotfix.csproj` 构建成功，0 警告、0 错误。
- `Assembly-CSharp.csproj` 构建成功，0 错误；存在项目原有 `UNT0006` 分析器警告。
- 未启动、停止或重启服务端。下一步需要用户在 Unity 双客户端分别选择不同初始武器，观察服务端 `[Combat] Hit accepted` 日志的 `WeaponId/Damage` 和双方敌人 HP 快照。

## 2026-08-26 - 命中距离改为按武器规则校验

用户测试不同武器伤害时遇到 `reason=Out of range`，误以为是 WeaponId 不匹配。实际 Handler 的顺序是先校验 WeaponId，再校验距离；日志已经进入距离阶段，说明武器身份校验已经通过。

本次保留距离校验并移除统一的 `EnemyConstants.HitRange=2.5`：如果服务端只检查 `EnemyId` 和 `WeaponId`，恶意客户端可以攻击地图另一边、隔墙或视野外的敌人。服务端必须使用自己的玩家位置和敌人位置做最终合法性判断。

`LoadoutCatalog.GetAttackRange` 当前规则：

- `StraightBulletWeapon`：7，匹配客户端 `WeaponDetectionSize=7` 的当前近似；真正的远距离飞行弹道后续应升级为服务端投射物/轨迹校验。
- `CircleBulletWeapon`：3，按 `OrbitDistance=2` 加基础玩家/敌人碰撞半径近似。
- `AreaBulletWeapon`：3，客户端 `OverlapSphere` 实际使用 `AttackRange * 0.5`，当前 `AttackRange=5`，再加碰撞体边缘近似。

拒绝日志示例现在会包含：

`[Combat] Hit rejected: ..., EnemyId=..., WeaponId=AreaBulletWeapon, Range=3.0, reason=Out of range`

命中日志仍包含服务端最终伤害：

`[Combat] Hit accepted: ..., WeaponId=AreaBulletWeapon, Damage=100, Hp=...`

验证：`Hotfix.csproj` 和 `Assembly-CSharp.csproj` 均构建成功，0 错误；没有启动或停止服务端。
## 2026-08-26 - 修复联机玩家死亡表现、死亡面板和血条绑定

用户反馈服务端死亡/复活日志正确，但客户端仍存在三个表现问题：玩家模型没有隐藏、DeathPanel 没有显示、HUD 血条没有随服务端 HP 变化。

本次处理：

- `PlayerStatusBridge` 和 `PlayerDeathPanelBridge` 改为查询 `LocalPlayerTag`。`PlayerTag` 是玩法标记，运行时预制体或远端实例出现时不适合作为本地玩家唯一查询条件；`LocalPlayerTag` 才是 `PlayerSpawnSystem` 给当前客户端实例写入的身份标签。
- `NetworkPlayerHealthSyncSystem` 的视觉处理同时覆盖玩家根实体和 `LinkedEntityGroup` 子实体。玩家预制体的主模型可能就在根实体上，只关闭子实体会导致“看起来没有死亡”。
- 死亡时添加 `DisableRendering`，只关闭渲染，不禁用实体。这样实体仍能保留 `NetworkRoomPlayer`、ECS 生命组件和服务端复活所需的运行时状态。
- 复活时移除 `DisableRendering`，重置 `CharacterDissolveAmount` 和 `CharacterDeathHandled`，并恢复碰撞体。
- 生命同步系统放在 `CharacterDeathSystem` 之后执行，确保本帧服务端快照的死亡状态能够覆盖旧的本地状态。

验证：

- `dotnet build Assembly-CSharp.csproj --no-restore` 通过，0 警告、0 错误。
- 未启动或停止服务端。
- 待 Unity 双客户端验证以下链路：`[FantasyNetMovement]` 收到 HP -> `[FantasyNetHealth]` 应用 HP -> DeathPanel 显示且模型隐藏 -> 服务端倒计时结束 -> 血条回满、模型恢复、面板隐藏。

## 2026-08-26 - 将远程敌人投射物插值修复补充进教程

用户确认远程敌人子弹已经可以创建和命中，但飞行表现存在一顿一顿的卡顿感，要求把修复后的完整流程补充到 HTML 教程中。

本次文档更新：

- `Doc/GenerateNetworkCombatLifecycleGuide.ps1` 新增两个连续步骤，解释服务端固定 Tick 与客户端渲染帧不同步时为什么需要插值。
- 教程逐行说明 `NetworkEnemyProjectileDisplay.TargetServerTick` 的作用：同一份快照会被多个 ECS 渲染帧重复读取，只有发现新的服务端 Tick 才能重置插值计时。
- 教程逐行说明新快照使用当前 `LocalTransform.Position` 作为 `FromPosition`，避免从上一份目标位置重新开始造成视觉回跳。
- 教程说明 `NetworkEnemyProjectileInterpolationSystem` 如何每个 ECS 帧推进 `ElapsedSeconds`，使用 `math.lerp` 在两份服务端位置之间连续过渡。
- 完整源码区加入 `Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyProjectileDisplaySystem.cs`，代码和步骤行号由生成器实时读取。
- 修正生成器的 `StringBuilder.ToString()` 插值写法，避免将生成器表达式原样输出到 HTML。

验证：重新运行 `pwsh -NoProfile -File Doc/GenerateNetworkCombatLifecycleGuide.ps1` 成功，生成 19 个步骤和 21 个完整源码文件；检查确认页面包含 `TargetServerTick` 和投射物显示系统完整源码。未启动或停止服务端。

## 2026-08-26 - V1联机 Wave 服务端权威生命周期

用户确认继续推进 V1，并要求参考单机波次切换逻辑，同时要求服务端和客户端按模块分文件夹。本次新增 `Wave` 模块，不使用 `Match` 命名。

### 为什么要单独做 Wave 模块

单机 `EnemyWaveSystem` 同时处理了配置读取、生成计时、清场判断、商店等待和胜利标记；联机不能让每个客户端各自执行这套规则，否则帧率和网络延迟会让两个客户端进入不同波次。因此联机把“什么时候生成/切换/结束”放在服务端房间状态中，客户端只接收结果和显示。

本轮暂不迁移单机商店和属性升级的“点击后放行下一波”规则，因为这部分还没有联机权威协议。如果直接复用本地 `PlayerShopState`，每个客户端都可能独立决定继续，产生状态分歧。当前联机采用服务端清场后固定等待 3 秒自动切波，后续再为卡牌选择设计全员确认协议。

### 服务端执行链

1. `EnemySimulationRunner.RunTick` 每个服务端固定 Tick 先移动/攻击敌人，再调用 `WaveSimulationRunner.RunTick(room)`。
2. Wave 模块先检查房间是否所有成员死亡；是则写入 `Room.WaveState=WaveDefeatState`，清理敌人并记录失败。
3. 还有待生成敌人时，调用 Enemy 模块的 `SpawnNextEnemy`；Enemy 只生成一只，不决定下一波。
4. 本波已经生成完且 `room.Enemies.Count==0` 时累计清场等待；达到 3 秒后进入下一波，或在最后一波结束时写入胜利。
5. 同一个服务端 Tick 广播 `G2C_EnemySnapshotMessage` 和 `G2C_WaveStateMessage`。结束 Tick 的敌人快照为空，客户端会清理远端敌人和投射物。
6. 所有 Wave 房间结束后，Enemy/Movement 的 Scene 级重复定时器停止，避免服务端继续空转。

### 客户端执行链

`G2C_WaveStateMessageHandler` 校验当前 Session 和 RoomId，把对象池消息复制成 `NetworkWaveSnapshot`；`FantasyNetworkEcsBridge` 再把它写入 `NetworkWaveState` ECS 单例。`WaveStatusBridge` 联机时优先读取该单例，`RestartPanelBridge` 也从同一状态判断胜利/失败，单机没有网络状态时仍走原 `EnemyWaveState`。

### 验证

- 已运行 `ECSSurvioursServer/Tools/ProtocolExportTool`，未手工修改生成协议代码。
- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端。待用户使用双客户端验证 Wave HUD、切波、胜利和失败表现。

## 2026-08-26 - 修复联机波次 NotifyView 通知

用户反馈：联机波次编号、剩余敌人和倒计时已经同步，但切换波次时 `NotifyView` 没有显示波次开始通知。

### 原因

`NotifyBridge` 原来只查询单机的 `EnemyWaveState`。联机模式下波次由服务端固定 Tick 推进，客户端只接收 `NetworkWaveState`；本地 `EnemyWaveState.CurrentWaveNumber` 不会随着服务端波次变化，所以通知条件永远不会触发。

### 修改

- `NotifyBridge` 新增 `NetworkWaveState` 查询，优先使用有效的服务端快照。
- 以 `RoomId + CurrentWaveNumber` 去重：同一波的每帧快照不会重复弹窗，换房后会重新显示新房间的第 1 波。
- `NetworkWaveState.HasBoss` 控制 Boss 波的第二行“高危Boss出现”提示。
- `G2C_WaveStateMessage` 新增 `HasBoss = 8`，服务端根据当前波次规则是否为 `EnemyTypes.Boss` 填充；已通过 Fantasy 协议导出器生成客户端和服务端代码。
- 当网络快照不存在或 `IsValid=false` 时，继续执行原有单机 `EnemyWaveState + EnemyWaveDefinition` 分支，避免影响单机模式。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端。待 Unity 验收第 1 波、普通切波、Boss 波和重复快照去重表现。

## 2026-08-26 - 联机结算后全员确认重新开始

用户反馈：所有波次结束后虽然显示了重新开始面板，但联机按钮不可点击；需求是房间内所有玩家都点击后才重新开始。

### 原因

`RestartPanelBridge.Configure` 原本在检测到联机 Wave 已结束时直接把按钮设为不可交互，而 `UIManager.RestartGameAsync` 只适合单机，因为它会直接重载本地 `GameScene`，无法保证房间内其他客户端同步。

### 实现流程

1. 客户端联机结算时点击 `BtnRestart`，发送无字段的 `C2G_RestartRoomMessage`。
2. 服务端根据 Fantasy `Session` 反查当前 `RoomPlayer`，把 `IsRestartReady` 设置为 `true`，并广播成员状态。
3. 如果仍有成员未确认，房间保持胜利/失败状态，所有客户端继续停留在结算面板。
4. 所有成员确认后，服务端保留已选择的角色和武器，重置所有玩家的 HP、死亡状态、位置、输入确认缓存，并调用 `EnemySimulationRunner.Start` 清理旧敌人、恢复第 1 波和服务端 Tick 循环。
5. 服务端广播重新开始后的房间状态；下一次 Wave/位置/敌人快照把 `WaveState` 恢复为进行中，客户端 `RestartPanelBridge` 自动隐藏面板，原有 ECS 玩家、武器和敌人显示系统继续工作。

### 为什么不让客户端直接重载场景

场景重载只改变一个客户端的本地状态，其他玩家可能仍停留在结算界面，或者继续使用已经结束的房间。把“是否全员同意”和“何时重置”放在服务端，才能让房间只有一个权威的重新开始时刻。

### 验证

- 已运行 Fantasy 协议导出器，新增 `C2G_RestartRoomMessage` 和 `RoomPlayerState.IsRestartReady` 已生成到客户端/服务端。
- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端。待 Unity 双客户端验收单人等待、全员确认、波次重置和表现恢复。

## 2026-08-26 - 修复重新开始后的 Wave 快照被客户端拒绝

用户测试时两个客户端都点击了重新开始，但仍停留在结算面板。

根因是 `EnemySimulationRunner.Start` 在重新启动服务端定时器时把全局 `EnemySimulationState.ServerTick` 重置为 0。客户端的 Wave 管理器会拒绝 `ServerTick` 小于上一局快照的消息，因此新一局虽然已经在服务端重置，客户端却继续保留胜利/失败状态。

本次修复：

- 服务端定时器重新启动时保留已有 `ServerTick`，保证快照序号始终单调递增。
- 全员确认完成后，重新开始处理器立即广播新的房间 Wave 状态；客户端不必等下一次定时器回调即可关闭结算面板。
- 继续保留角色/武器配置，仅重置玩家生命、位置、输入缓存、敌人和 Wave 进度。

服务端和 Unity 客户端构建均通过，未启动或停止服务端。待双客户端重新验证一方等待、双方确认、面板关闭和第 1 波重新生成。

## 2026-08-26 - 修复全员重新开始时 Scene 模拟状态被释放

用户反馈：两个客户端都点击“重新开始”后仍停留在结算界面。

检查 Fantasy `Entity.Dispose()` 后确认，`Dispose()` 会把实体从 Scene 移除、将 `RuntimeId` 和 `Id`
清零，并把对象返回对象池。`EnemySimulationState` 和 `MovementSimulationState` 都是 Scene 级
状态，里面保存着客户端用来过滤旧快照的 `ServerTick`，不能在每局结束时释放。

本次修改：

- `EnemySimulationRunner.StopIfNoPlayingRooms` 停止定时器但保留 `EnemySimulationState`，下一局继续使用递增 Tick。
- `PlayerMovementSimulationRunner.StopIfNoPlayingRooms` 做同样处理，避免位置快照序号回退。
- `RoomManagerComponentExtensions.TryRestartRoom` 全员确认后同时调用 `StartFixedTick` 和 `EnemySimulationRunner.Start`，恢复玩家移动和敌人 Wave 两套独立循环。

这样客户端会接受新一局的 `WaveState=进行中` 快照，结算面板可以关闭；玩家输入、位置广播、敌人生成和敌人快照也会一并恢复。未启动或停止服务端，待用户重新构建并进行双客户端验证。

## 2026-08-26 - 生成联机 Wave、提示、结算与重新开始教程

用户要求把最近完成的一系列网络流程整理成和之前一样的逐行 HTML 教程，帮助理解“波次如何切换、提示面板为什么只显示一次、波次结束后如何结算、两个客户端如何共同重新开始”。

新增：

- `Doc/GenerateNetworkWaveRestartGuide.ps1`：教程生成器。它从当前工作区读取源代码，自动生成代码行号和跳转锚点；后续相关代码变更后可以重新运行它更新页面。
- `Doc/NetworkWaveRestartGuide.html`：16 个可切换步骤，覆盖以下完整调用链：
  `C2G_StartRoomRequestHandler -> EnemySimulationRunner -> WaveSimulationRunner -> WaveStateBroadcastHelper -> G2C_WaveStateMessageHandler -> FantasyNetworkManager -> FantasyNetworkEcsBridge -> WaveStatusBridge/NotifyBridge/RestartPanelBridge -> C2G_RestartRoomMessageHandler -> TryRestartRoom`。

教程中特别解释：

- `WaveState`、`CurrentWaveNumber`、`IsWaveEnded` 三个字段的区别。
- 为什么 Wave 计时和切波必须由服务端固定 Tick 决定。
- 为什么客户端收到消息后要先复制成纯值快照，再写入 ECS `NetworkWaveState`。
- 为什么 HUD、NotifyView 和 RestartPanel 都读取同一个网络 ECS 状态，但各自负责不同表现。
- 为什么重新开始按钮只发送“当前玩家同意”的消息，不能由客户端直接重载场景。
- 为什么服务端必须等待所有成员确认，并同时恢复 Movement/Enemy 两个定时器。
- 为什么 `ServerTick` 跨局必须递增，以及 `Entity.Dispose()` 会导致重开快照被客户端拒绝的根因。

验证：生成器运行成功，输出 16 个步骤和 13 个完整源码文件；检查 HTML 不含字面量 `.ToString()` 占位符。未启动或停止服务端。

## 2026-08-26 - V1 Wave 模块代码瘦身

用户要求在继续接入升级/商店联机同步前，先对最近完成的 Wave、提示、结算和重新开始相关代码进行一次优化瘦身。

本次只处理确认不会改变行为的重复代码：

- `NotifyBridge` 原来在联机和单机分支中分别构造相同的波次提示、设置 2 秒计时器和记录已显示波次；现在统一由 `ShowWaveNotification` 完成，并保留 `RoomId + WaveNumber` 去重规则。新房间即使也是第 1 波，也会先重置去重游标并正常显示提示。
- `WaveStateBroadcastHelper` 原来对当前波次索引做两次边界判断；现在一次缓存 `hasWaveRule` 和 `waveRule`，剩余秒数与 Boss 判断共用同一规则。
- `WaveSimulationRunner.Advance` 原来多次读取 `EnemyConstants.Waves[nextIndex]`；现在缓存 `nextRule`，波次数量和日志类型使用同一份配置。

明确保留的结构：`NetworkWaveSnapshot` 是跨网络回调保存的托管纯值，`NetworkWaveState` 是 ECS 组件；`WaveStatusBridge`、`NotifyBridge`、`RestartPanelBridge` 虽然都读取 Wave，但分别负责 HUD、一次性提示和结算流程，不能合并，否则会把表现生命周期重新交错。

验证：服务端 `Hotfix.csproj` 和 Unity `Assembly-CSharp.csproj` 均构建通过，0 警告、0 错误；已重新生成 `Doc/NetworkWaveRestartGuide.html`（16 个步骤、13 个完整源码文件）；未启动或停止服务端。

## 2026-08-26 - V1联机 WaveDuration 与波次 HUD 倒计时同步

用户确认剩余敌人数同步没有问题，要求继续同步游戏内 Wave HUD 的“波次剩余时间”。本次复用已有 `G2C_WaveStateMessage.RemainingSeconds`，没有增加重复协议字段。

### 配置来源

单机 `Assets/SO/EnemyWave/EnemyWaveConfig.asset` 当前波次时长为：

- 第 1 波：`200` 秒
- 第 2 波：`10` 秒
- 第 3 波：`40` 秒

服务端 `EnemyConstants.Waves` 的 `EnemyWaveRule` 增加 `Duration`，并使用同样的值。当前仍是 V1 手动同步配置，后续接入 Luban 后应由服务端配置表统一读取。

### 服务端流程

1. `WaveSimulationRunner.RunTick` 每个房间独立累加 `Room.EnemyWaveElapsedTime`。
2. `WaveStateBroadcastHelper.Broadcast` 查当前波次的 `Duration`，计算 `ceil(Duration - ElapsedTime)`，写入 `RemainingSeconds`。
3. 客户端收到 `G2C_WaveStateMessage` 后，原有 `G2C_WaveStateMessageHandler -> FantasyNetworkManager -> FantasyNetworkEcsBridge` 链路会把秒数复制到 `NetworkWaveState.RemainingSeconds`。
4. `WaveStatusBridge` 已经读取 `NetworkWaveState.RemainingSeconds`，因此 `WaveStatusView` 会显示截图中的“波次剩余时间 XX 秒”。
5. 本波敌人全部生成且全部死亡，或持续时间到达后，服务端设置 `IsWaveEnded=true`；HUD 在等待下一波时显示“波次结束”，避免继续显示上一波的倒计时。

### 为什么服务端要计时

如果客户端各自用 Unity `Time.deltaTime` 计算波次时间，帧率、暂停、失焦和网络延迟都会让 A/B 客户端的数字不同。服务端固定 Tick 是唯一时间来源，客户端只显示快照结果；两端即使渲染帧率不同，也会在同一个服务端状态上更新。

### 验证

- 已运行 Fantasy 协议导出器；本次没有修改 `.proto`，生成代码无需重新手工处理。
- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端。待 Unity 双客户端验证波次秒数和剩余敌人数一致，以及倒计时归零后的波次切换。

## 2026-08-26 - V1 联机属性升级与商店接入前的单机流程分析

用户要求把现有属性升级和商店接入联机，并明确先从单机玩法分析开始。本次先不改协议和运行时逻辑，避免把单机 ECS 状态误当成联机权威状态。

单机完整链路如下：

1. `EnemyWaveSystem` 判断本波是否清空，并等待属性选择和商店继续命令；这些判断都发生在当前客户端 ECS World。
2. `PlayerUpgradeOptionGenerationSystem` 从 `UpgradeCardPoolEntry` Buffer 抽取属性卡，写入 `UpgradeCardOption` Buffer，并通过 `UIManager` 打开属性面板。
3. `UpgradeAttrPanelBridge` 只把 UI 点击的索引写入 `PlayerUpgradeChoiceState.SelectedIndex`；`PlayerUpgradeSelectionSystem` 读取索引、清理选项、减少待选次数，再调用 `CardEffect.ApplyEffect` 修改玩家运行时组件。
4. 属性选择全部完成后，`PlayerShopSystem` 准备商店卡并打开商店面板。
5. 商店 UI 的购买、刷新、锁定、继续操作写入 `PlayerShopCommand`；`PlayerShopSystem` 在 ECS 更新中校验金币、槽位和卡牌状态，应用效果，最后把 `PlayerShopState.IsReadyToContinue` 写为 true。
6. 单机的金币、随机结果、卡牌 Buffer、属性运行值和继续状态都只存在本地 ECS，因此没有跨客户端一致性问题。

联机接入的核心边界：

- 客户端不能上传 `Price`、`Damage`、`MoveSpeed` 或最终生命值；这些字段必须由服务端目录和 `RoomPlayer` 状态决定。
- 客户端提交稳定 `CardId`，不能提交 UI 索引作为业务身份；索引只属于本地显示顺序。
- 服务端必须保存每个成员的结算阶段和完成状态，并在全员完成后才推进房间波次。
- 客户端收到服务端卡牌和结果后，仍可复用现有 ECS/UI 表现，但不能再由本地系统决定联机波次何时切换。

后续实现顺序确定为：先做属性卡选择最小闭环并双客户端验证，再做商店购买/刷新/锁定，最后做全员完成商店后的服务端放行。未启动、停止或重启服务端。

## 2026-08-26 - V1 联机属性升级第一阶段

本次开始把属性升级接入联机，商店暂不修改。目标是先验证“服务端权威卡牌选择”这一条最小链路。

### 协议

- `G2C_UpgradeStateMessage`：服务端给每个成员发送自己的属性卡选项和房间完成进度。
- `UpgradeCardState`：只携带稳定 `CardId` 和服务端规则数值，客户端不能反向提交这些最终数值。
- `C2G_SelectUpgradeCardRequest`：客户端提交用户点击的 `CardId`。
- `G2C_SelectUpgradeCardResponse`：返回服务端应用后的 MaxHp、CurrentHp、MoveSpeed、PickupRange 和 PickupSpeed。
- 已运行 Fantasy 协议导出器，未手工编辑生成协议文件。

### 服务端流程

1. `WaveSimulationRunner` 检测到本波敌人已经清空后调用 `UpgradeSettlementHelper.TryBegin`。
2. `UpgradeCardCatalog` 生成当前 V1 的四张属性卡，并把稳定 CardId 保存到每个 `RoomPlayer`。
3. `UpgradeStateBroadcastHelper` 为每个 Session 发送自己的卡牌列表；服务端进入等待属性选择阶段，Wave 不再继续计时切换。
4. 客户端提交 CardId 后，`C2G_SelectUpgradeCardRequestHandler` 通过 Session 反查 RoomPlayer。
5. `UpgradeSettlementHelper.TrySelect` 校验 CardId 必须属于该成员本轮选项，然后修改服务端权威运行属性。
6. 当所有成员都选择完成时，服务端清除结算阶段并恢复原有 Wave 清场等待；下一 Tick 才会继续推进，避免客户端之间提前进入下一波。

### 客户端流程

1. `G2C_UpgradeStateMessageHandler` 校验 Session 和 RoomId，将对象池消息复制成 `NetworkUpgradeSnapshot`。
2. Handler 根据 `IsOpen` 调用 UIManager 显示或隐藏现有 `UpgradeAttrPanel`。
3. `UpgradeAttrPanelBridge` 联机时使用服务端选项，利用本地烘焙卡池补充图标和描述；显示规则数值的最终来源仍是服务端。
4. 点击卡牌时提交稳定 CardId，不再写入本地 `PlayerUpgradeChoiceState`。
5. 收到 RPC 响应后，将服务端返回的生命、移速和拾取数值写入本地 ECS；这一步只负责表现和本地玩法读取，权威值仍保留在服务端。
6. 联机时停用本地属性生成/选择系统，防止本地随机卡牌与服务端结果交错；单机分支不变。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端。

## 2026-08-27 - 商店武器卡首次获得与重复购买升级

用户要求：商店中的武器卡第一次购买时获得新武器；已经拥有该武器后再次购买时升级已有武器，不重复占用武器栏位，并且其他客户端能看到这名玩家的新武器和升级后的表现。

### 服务端的权威流程

1. 客户端仍然只提交稳定的 `CardId`，不提交伤害、冷却或武器等级。
2. `ShopSettlementHelper.TryPurchase` 通过 `Session` 反查当前 `RoomPlayer`，检查商店阶段、卡牌是否属于该玩家以及金币是否足够。
3. 如果卡牌是武器卡，服务端先在 `RoomPlayer.Weapons` 中查找同一个 `WeaponId`：找不到时检查 6 把不同武器的栏位上限并创建 Level 1 状态；找到时调用 `ShopCardCatalog.UpgradeWeapon` 修改已有运行时数值。
4. 校验全部通过后才扣金币并移除商店卡；升级失败会把金币退回，因此不会出现“拒绝但已扣款”。
5. RPC 响应返回购买后的完整武器列表，购买者立即可以应用最新值；同时广播房间状态，把所有成员的武器列表同步给其他客户端。

### 客户端本地玩家流程

`UpgradeShopPanelBridge.PurchaseNetworkCardAsync` 收到 RPC 后，将服务端返回的每把武器转换为 `NetworkWeaponRuntimeSnapshot`，交给 `NetworkWeaponRuntimeApplier`。首次获得会添加对应 ECS 武器组件；重复购买会覆盖数值但保留正在运行的冷却和领域实体引用。

### 客户端远端玩家流程

`FantasyNetworkManager.SetMembers` 复制 `RoomPlayerState.Weapons`，`FantasyNetworkEcsBridge` 再把它们写入 `NetworkRoomWeapon` Buffer。`NetworkRemoteWeaponDisplaySystem` 按每个远端玩家的完整武器列表计算签名：

- 新增武器、等级或运行参数变化会触发一次重建；没有变化时不重复创建实体。
- 环绕武器按服务端 `OrbitCount` 创建多个显示实体，并由网络环绕系统跟随玩家旋转。
- 领域武器创建一个跟随远端玩家的显示实体，缩放使用服务端 `AttackRange`。
- 直线武器不创建常驻假子弹，只在 `NetworkRemoteWeaponFire` 收到开火事件时生成飞行子弹。

### 本次工程修复

- 购买武器后补发 `RoomStateBroadcastHelper.Broadcast(room)`，修复“购买者能看到、其他客户端收不到”的状态缺口。
- `NetworkWeaponRuntimeApplier.ApplyArea` 升级时不再把 `AreaBulletWeaponReference.AreaEntity` 重置为 `Entity.Null`，避免旧领域残留或重复生成。
- 新增 `NetworkWeaponRuntimeApplier.cs.meta` 并把脚本加入旧版 `Assembly-CSharp.csproj`，确保 Unity 编辑器和命令行构建都编译该文件。
- 远端武器显示 Buffer 为每个实体记录所属 `WeaponId`，并在结构变化前复制 DynamicBuffer，避免句柄失效。

### 构建与限制

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore`：0 警告、0 错误。
- `Main.exe` 当时仍在运行并锁定 `Server/Main/bin/Debug/net8.0/Entity.dll`，因此 `Main.csproj` 构建被文件占用阻止；没有强制结束该进程，也没有启动服务端。

## 2026-08-27 - 修复客户端武器卡购买按钮被错误禁用

测试时发现商店中的武器卡购买按钮呈灰色。原因不是服务端拒绝购买，而是客户端 `UpgradeShopPanelBridge.RefreshFromNetwork` 仍保留早期临时逻辑：`CanBuy` 条件中包含 `!isWeapon`，因此所有网络武器卡都会在发送请求前被 UI 禁用。

本次将条件改为只检查：商店是否打开、当前玩家是否已经点击继续、金币是否足够。武器卡和道具卡现在都能进入购买请求；服务端仍会检查卡牌归属、商店阶段、金币、武器栏位和首次获得/重复升级规则，客户端不能绕过这些校验。

验证：`dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal` 通过，0 警告、0 错误；未启动或停止服务端。

## 2026-08-27 - 接入联机武器卡首次获得/升级描述

单机商店中的武器卡描述分为两种状态：玩家尚未拥有武器时显示 `WeaponBaseDescription`，并把基础伤害、冷却、范围等占位符替换成卡牌配置中的基础值；玩家已经拥有武器时显示 `WeaponUpgradeDescription`，读取当前 ECS 武器值并模拟一次升级，替换 `Old` 和 `New` 占位符。

联机商店之前只把武器卡当作普通卡牌显示，因此一直显示通用描述。现在 `UpgradeShopPanelBridge.RefreshFromNetwork` 对武器卡调用已有的 `GetWeaponEffectDescription`：

1. 通过 `WeaponCardEffectRegistry.HasWeapon` 判断本地玩家是否已有该 `WeaponId`。
2. 没有武器时调用 `CardDescriptionReplace.GetWeaponBaseDescription`，使用烘焙的基础配置替换占位符。
3. 已有武器时使用 `WeaponCardEffectRegistry.TryGetUpgradeDescriptionValues`，由直线、环绕、领域各自的处理器计算升级前后数值，再替换升级描述中的占位符。
4. 这一步只负责界面预览；购买价格、是否允许购买和最终武器运行时数值仍以服务端为准。购买成功后服务端返回的武器状态先写入本地 ECS，下一次 UI 刷新就会显示新的升级前数值。

验证：`dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal` 通过，0 警告、0 错误；未启动或停止服务端。

## 2026-08-27 - 接入属性面板和商店刷新

用户要求：属性面板和商店面板都支持刷新，刷新必须消耗局内金币，并参考单机刷新逻辑接入联机玩法。

### 服务端流程

1. 客户端只发送空的刷新请求，不携带费用、卡牌索引或卡牌内容。
2. 服务端通过当前 Session 找到 `RoomPlayer`，检查当前是否处于可刷新阶段、玩家是否已经确认，以及金币是否足够。
3. 校验通过后，服务端扣除当前刷新费用，刷新次数加一，下一次费用翻倍，并按房间、波次、玩家和刷新次数生成稳定的新卡顺序。
4. 服务端更新该玩家的当前卡牌 ID 列表，然后广播新的属性/商店状态；响应中同时返回金币、下一次费用、刷新次数和新卡牌。
5. 任意校验失败都会返回错误码，不会扣金币，也不会改变卡牌列表。

### 客户端流程

1. 属性面板或商店 ViewModel 判断金币是否足够，并由 Bridge 发起对应 RPC；Bridge 使用进行中标记防止重复发送。
2. 服务端响应成功后，`FantasyNetworkManager` 立即将响应复制为新的本地快照，避免等待异步广播才更新界面。
3. Bridge 把服务端金币写回 `PlayerGold`，因此局内 HUD 也会马上显示正确余额。
4. 属性 Bridge 使用服务端 `RefreshCost`、`Gold` 和完整卡牌 ID 列表构建属性卡 ViewModel；商店 Bridge 使用服务端 `RefreshCost`、`Gold` 和 Item/Weapon 卡列表构建商店 ViewModel。
5. 属性面板的状态签名包含每张卡的 CardId、刷新次数、费用和金币，确保“卡牌数量不变但顺序改变”时仍会重绘。

### 单机与联机边界

- 单机仍由本地 ECS 扣款并抽卡，原有体验不变。
- 联机客户端不再本地扣款或本地抽卡，服务端是金币和卡牌的唯一权威来源。
- 商店锁定协议仍未接入；本次刷新会按服务端当前实现重新生成完整商店卡列表。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore`：0 警告、0 错误。
- `dotnet build ECSSurvioursServer/Server/Main/Main.csproj --no-restore`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore`：0 警告、0 错误。
- 未启动、停止或重启服务端，待用户进行联机刷新验收。

## 2026-08-27 - 波次切换时按最终最大生命回满

用户要求：玩家在一波中受到伤害后，进入下一波时应恢复满血；如果属性卡或商店道具提高了最大生命，恢复目标必须是加成后的最大生命。

### 实现

- 参考单机 `EnemyWaveSystem` 的切波分支，在服务端 `WaveSimulationRunner.Advance` 中加入回满逻辑。
- 服务端先在属性/商店结算阶段应用 `MaxHp` 加成，再在真正开始下一波时执行 `player.CurrentHp = player.MaxHp`。
- 生命值仍由服务端权威维护，并由已有玩家状态快照广播；客户端收到快照后更新 ECS 的 `CharacterCurrentHp`，血条沿用原有 UI 绑定。
- 没有擅自修改死亡复活计时器；死亡玩家仍遵循现有服务端复活生命周期，回满逻辑只负责下一波的生命值目标。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore`：0 警告、0 错误。
- 未启动、停止或重启服务端，待用户进行双客户端波次回血验收。

## 2026-08-27 - 商店全员确认后立即进入下一波

用户要求：当前商店阶段所有玩家都点击“继续”后，不再等待原来的 3 秒，直接进入下一波；未来仍保留可重新配置等待时间的能力。

### 实现

- 将 `EnemyConstants.WaveClearDelay` 从 `3f` 改为 `0f`。
- `WaveSimulationRunner` 原有流程不变：商店阶段归零后检查该配置，配置为 0 时直接调用 `Advance`。
- 提前清空敌人后、打开属性/商店前的 `WaveSettlementDelay=2f` 不受影响；它仍用于让玩家看清本波清场结果。
- 未来若需要等待，只需修改 `WaveClearDelay` 的配置值即可。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore`：0 警告、0 错误。
- 未启动、停止或重启服务端，待用户进行双客户端商店继续与立即切波验收。

## V1 商店卡池类型边界强化（2026-08-27）

- `ShopCardCatalog.IsShopCard` 统一定义商店允许的效果类型，只接受 `Item` 和 `Weapon`。
- 服务端在生成成员商店列表、广播商店快照和处理购买请求时都执行类型校验，避免以后扩展目录时把 `Attribute` 卡误发给客户端或误接受购买。
- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore`：0 警告、0 错误。
- `dotnet build ECSSurvioursServer/Server/Main/Main.csproj --no-restore`：0 警告、0 错误。
- 未启动、停止或重启服务端。

## 2026-08-27 - 修正局内金币生命周期

用户明确了金币设计：金币是单局内资源，敌人死亡后应生成掉落物，玩家拾取掉落物后才获得金币；当前阶段不能在服务端确认击杀时直接发放金币。同时，重新开始对局必须清空上一局金币，并用新的初始金币开始。

### 实现

- 删除 `C2G_EnemyHitMessageHandler` 中的 `player.Gold += ...` 直发逻辑和敌人类型金币奖励表。
- 在 `RoomPlayer` 增加 `InitialMatchGold = 50`，作为局内金币唯一初始值定义。
- `EnemySimulationRunner.ResetRoom` 在正式开始和重新开始时把每名成员的金币设置为 50；角色选择/大厅阶段创建成员仍保持 0，避免未进入对局就拥有局内资源。
- `TryRestartRoom` 同样写入 50，确保重开流程的代码语义清晰，且不继承上一局余额。
- 后续金币掉落物系统应在玩家实际拾取时修改 `RoomPlayer.Gold`，并通过网络状态快照同步到客户端。

为保证初始金币不只存在服务端，本次同时给 `PlayerPositionState` 增加 `Gold` 字段并重新导出协议。服务端位置快照携带每名玩家的权威金币，客户端 `NetworkPlayerHealthSyncSystem` 将其写入 `PlayerGold`，因此进入正式对局后 HUD 也能显示 50；未来掉落物拾取增加金币时会复用同一条同步路径。

## 2026-08-27 - 修正升级卡与商店卡的类型边界

用户发现商店错误地显示了属性卡。原因是早期 V1 服务端 `ShopCardCatalog` 临时放入了几张属性卡，和单机商店根据 `PoolType=Shop` 筛选的规则不一致。

本次将服务端商店目录改为只包含现有 Unity 卡池中的 `HatItem`、`AreaBulletWeapon`、`CircleBulletWeapon` 和 `StraightBulletWeapon`。属性卡仍只由 `UpgradeCardCatalog` 提供给升级阶段。商店快照中的 `EffectType` 现在分别是 Item=2 或 Weapon=1，客户端可以正确选择道具卡/武器卡的显示路径。

武器购买暂未开放：当前服务端还没有多武器栏位、武器等级和武器表现的权威状态。为避免购买武器后只扣金币却没有获得效果，服务端拒绝 Weapon 购买请求，客户端也将其购买按钮置为不可用；Item 卡购买流程保持正常。

### 验证

- 未修改协议，不需要运行协议导出器。
- 服务端构建将在本次修改后执行；未启动、停止或重启服务端。

## 2026-08-27 - 提前清空敌人后延迟两秒再进入结算

用户要求：如果玩家在波次持续时间结束前就杀光了所有敌人，不要在最后一只敌人消失的同一个 Tick 立即弹属性或商店面板，而是延迟 2 秒再进行波次结算。

### 实现

- 在 `Room` 增加 `WaveSettlementDelayTimer`，专门记录“提前清场到打开结算”的等待时间。
- 在 `EnemyConstants` 增加 `WaveSettlementDelay = 2f`，使用服务端固定 Tick 累计，不使用客户端的 `Time.deltaTime`。
- `WaveSimulationRunner` 在确认本波已全部生成且场上已无敌人后，先将 `IsWaveEnded` 设为 true，累计 2 秒；计时未完成时不调用属性或商店结算。
- 持续时间到达的路径会直接把结算计时器设为满值，因此不会多出 2 秒；商店完成后的原有 `WaveClearDelay=3秒` 仍单独生效。
- 新波次开始和房间重置时清零结算计时器，避免对象池复用或重新开始继承上一波的等待时间。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端。
- 待 Unity 双客户端验证属性牌出现、CardId 选择、服务端日志和属性效果。商店仍未接入。

## 2026-08-26 - V1 联机商店第一阶段

属性选择双客户端验收通过后，继续接入商店主流程。本次范围是显示、购买和全员继续，暂不加入刷新和锁定。

### 服务端流程

1. 属性选择全部完成后，`WaveSimulationRunner` 调用 `ShopSettlementHelper.TryBegin`。
2. `ShopCardCatalog` 为每个成员生成本轮商店卡 ID；`ShopStateBroadcastHelper` 发送卡牌、金币和全员继续进度。
3. 客户端购买时只提交 `CardId`，`C2G_PurchaseShopCardRequestHandler` 通过 Session 反查成员。
4. `ShopSettlementHelper.TryPurchase` 校验商店阶段、卡牌归属和金币，然后扣款并应用服务端属性效果。
5. 客户端点击继续发送 `C2G_ContinueShopMessage`；服务端只有在所有成员都确认后才关闭商店阶段，Wave 才恢复推进。

### 客户端流程

1. `G2C_ShopStateMessageHandler` 校验 Session/RoomId，保存 `NetworkShopSnapshot`，并显示或隐藏现有 `UpgradeShopPanel`。
2. `UpgradeShopPanelBridge` 联机时从服务端快照构造卡牌 ViewModel；图标、名称和描述从本地烘焙卡池补齐，价格和是否可购买以服务端快照为准。
3. 购买按钮提交稳定 CardId；收到响应后将服务端金币、生命、移速和拾取属性写入 ECS。
4. 继续按钮只发送网络消息，不直接修改本地 `PlayerShopState`，避免单个客户端提前进入下一波。

### 暂未接入的功能

- 刷新需要服务端保存刷新次数、刷新费用和锁定卡列表，暂不复用单机 `PlayerShopCommand`。
- 锁定需要服务端保存每个成员的卡牌保留状态，暂不由客户端单独切换。
- 武器购买需要扩展服务端武器栏位/等级和客户端远端武器表现，当前商店目录先使用可直接应用属性的卡牌。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端。
- 待 Unity 双客户端验收商店显示、购买效果、一方等待和全员继续。

补充：发现服务端金币已经迁移为权威字段，但敌人死亡时尚未发放奖励，导致商店永远无法购买。本次在 Enemy Combat 模块按单机敌人配置补上金币奖励：普通敌人 1、远程敌人 2、Boss 10；击杀日志会打印 `GoldReward` 和当前 `Gold`。服务端构建重新通过，未启动服务端。

## 2026-08-27 - 波次结算到下一波完整流程文档

新增 `network-wave-settlement-guide.html` 交互式流程文档（位于线程可视化目录）。文档按真实代码执行顺序覆盖：

1. 服务端固定 Tick 判定清场、提前清场 2 秒延迟和波次结束。
2. 属性结算的按玩家独立开启、属性卡快照、CardId 校验和属性效果应用。
3. 属性完成后立即打开商店，以及商店只使用 Item/Weapon 卡的原因。
4. 商店刷新、金币校验、购买 RPC、道具多属性效果和武器首次获得/重复升级。
5. 服务端响应进入客户端快照，再由 `NetworkRuntimeStatsApplier` 与 `NetworkWeaponRuntimeApplier` 写入 ECS。
6. 全员点击继续、面板锁定、按最终最大生命值回满血，以及下一波状态广播和敌人生成。

文档支持顶部流程导航和每一步的上一步/下一步跳转，代码旁边标注了真实文件路径与方法范围，便于按执行链学习服务端、协议、客户端 UI 和 ECS 的职责边界。

## 2026-08-27 - 波次结算、属性与商店模块代码瘦身

本次只整理已验收的 Wave/Upgrade/Shop 结算代码，不改变协议字段、卡牌规则、金币规则、玩家独立推进或全员继续条件。

### 调整

- 在 `RoomPlayer` 增加 `ResetSettlementState()`，统一清理当前波次的属性选择、属性刷新、商店卡牌、商店刷新和继续确认状态。
- 新建成员、进入角色选择、重新开始、进入 Playing 和切换下一波都改为调用同一个重置入口，删除分散的重复字段赋值。
- 保留 `UpgradeSettlementHelper` 与 `ShopSettlementHelper` 的边界：属性卡仍由 Upgrade 模块处理，Item/Weapon 仍由 Shop 模块处理；没有为了减少行数而合并两个不同生命周期的阶段。
- 保留客户端 Handler、Network Snapshot、UI Bridge 和 ECS Applier 的分层，避免网络回调直接写 UI/ECS 造成跨帧状态问题。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端。

## 2026-08-26 - 联机属性与商店改为按玩家独立推进

用户指出原流程存在房间级阻塞：一个玩家没有属性升级时，仍然必须等待其他玩家完成属性选择后才能看到商店。这里的关键不是把房间阶段字段全部删除，而是把“玩家是否完成自己的结算”从房间全局状态中拆出来。

### 服务端状态调整

- `RoomPlayer.PendingUpgradeSelections` 表示该成员当前还要选择几次属性；为 0 时直接跳过属性面板。
- `RoomPlayer.IsShopOpen` 表示服务端是否已经给该成员打开商店；它和 `IsShopReady` 分离，避免把“还没轮到商店”和“已经打开但没点继续”混成一个状态。
- 对象池复用、重新开始、进入下一波时都会显式清理并重新初始化这些字段，不能依赖字段声明时的默认值。

### 新流程

1. `WaveSimulationRunner` 清场后调用 `UpgradeSettlementHelper.TryBegin`，按成员的待选次数分别准备属性卡。
2. `UpgradeStateBroadcastHelper` 对每个 Session 单独设置 `IsOpen`；有待选次数的玩家显示属性面板，没有待选次数的玩家收到关闭状态。
3. 某个玩家提交最后一张属性卡后，服务端先广播该玩家属性面板关闭，再调用 `ShopSettlementHelper.TryBegin`，立即只为该玩家打开商店。
4. 没有属性选择的玩家会在同一轮 `ShopSettlementHelper.TryBegin` 中直接打开商店；因此他不需要等待其他成员的属性选择。
5. `C2G_ContinueShopMessage` 仍然只确认当前成员。服务端只有在每名成员都完成属性并点击商店继续后，才把 `ShopPhase` 清零，Wave 才能进入下一波。

### 当前临时规则与后续替换点

当前项目还没有经验值和怪物掉落物模块，为了保持已有属性卡测试，每名玩家每波暂时初始化 1 次待选属性。将来接入掉落和升级结算时，只需在该结算点写入 `PendingUpgradeSelections`，不需要重写商店或 Wave 的同步流程；没有升级的玩家写入 0 即可直接进入商店。

### 验证

- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- 未启动、停止或重启服务端，待用户进行双客户端行为验收。

## 2026-08-27 - 商店点击继续后保留面板但锁定交互

用户明确商店阶段的表现规则：单个玩家点击“继续”后，自己的商店不能立即消失；面板要保留，让玩家知道自己已经确认，同时不能继续购买、刷新、锁定或重复点击继续。等房间内所有玩家都点击后，服务端才关闭商店并让 Wave 进入下一步。

### 实现

1. 在 `G2C_ShopStateMessage` 增加 `IsReady`，它只描述当前 Session 对应的成员是否已经确认商店。
2. 服务端 `ShopStateBroadcastHelper` 将 `IsOpen` 作为“面板是否可见”，将 `IsReady` 作为“当前玩家是否已确认”。确认后仍发送 `IsOpen=true`，全员完成后才发送 `IsOpen=false`。
3. 客户端 `NetworkShopSnapshot` 保存 `IsReady`；`UpgradeShopPanelBridge` 把它传给 ViewModel。
4. `UpgradeShopPanelViewModel` 增加 `CanInteract`，并由 View 统一禁用刷新、继续和每张卡的购买/锁定按钮。网络分支也增加保护，避免过期回调再次提交操作。
5. 联机锁定尚未有服务端协议，因此点击锁定不会再修改本地 ECS，避免产生客户端看似成功但服务端不知情的假状态。

### 验证

- 已修改 `OuterMessage.proto` 并运行 Fantasy 协议导出器，未手工修改生成代码。
- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore --verbosity:minimal`：0 警告、0 错误。
- `dotnet build Assembly-CSharp.csproj --verbosity:minimal`：0 错误；项目原有 `UniTask` 分析器警告 1 条。
- 未启动、停止或重启服务端。

## 2026-08-27 - V1 联机掉落物与经验结算

本次参考单机 `ExperienceDropSpawnSystem`、经验/金币拾取和升级阈值逻辑，接入联机掉落闭环。服务端是唯一权威来源，客户端只负责显示和提交拾取意图。

### 服务端执行链

1. `C2G_EnemyHitMessageHandler` 将敌人生命降到 0 后调用 `LootDropHelper.SpawnForEnemy`。
2. `LootDropHelper` 在房间的 `LootDrops` 字典中创建 Fantasy `LootDrop` Entity；普通、远程、Boss 的经验/金币数值暂时对应 Unity 预制体配置（10/10、10/2、10/10）。
3. `EnemySimulationRunner` 每个固定 Tick 调用 `LootSnapshotBroadcastHelper`，发送房间当前仍存在的完整掉落列表。
4. 客户端接近掉落物后发送 `C2G_PickupLootMessage(DropId)`；`C2G_PickupLootMessageHandler` 通过 Session 反查玩家，校验房间、存活状态、DropId 和服务端位置距离。
5. 校验通过后才从 `Room.LootDrops` 删除掉落，并将金币写入 `RoomPlayer.Gold`，或将经验写入 `RoomPlayer.Experience`。经验跨过阈值时增加 `Level`、推进 `NextLevelExperience`，并增加 `PendingUpgradeSelections`。
6. 下一份 `G2C_PlayerSnapshotMessage` 同步 Gold、Experience、Level、NextLevelExperience 和 PendingUpgradeSelections；掉落快照不再包含已拾取的 DropId。

### 客户端执行链

1. `G2C_LootSnapshotMessageHandler` 校验 Session/RoomId 后复制成 `NetworkLootSnapshot`，不保存对象池消息。
2. `FantasyNetworkEcsBridge` 把快照复制到 `NetworkLootDrop` DynamicBuffer。
3. `NetworkLootDisplaySystem` 根据 EnemyWaveAuthoring 烘焙的掉落预制体引用创建显示实体；上一份存在、这一份消失的 DropId 会被销毁。
4. `NetworkLootPickupSender` 只检测本地玩家附近的网络掉落，发送一次拾取意图；它不直接修改 `PlayerGold`、`PlayerExperience`。
5. 联机身份有效时，单机的 `ExperienceDropSpawnSystem`、`ExperiencePickupSystem`、`GoldPickupSystem`、`PlayerLevelSystem` 和 `PlayerUpgradeStateSystem` 自动跳过，避免重复生成或本地作弊式加成。
6. 服务端经验产生的 `PendingUpgradeSelections` 决定波次结算：大于 0 才打开属性面板，等于 0 的玩家直接进入商店；属性选择完成后仍按既有独立玩家流程打开商店。

### 当前边界

- 掉落数值暂时写在 `LootConstants`，后续接入 Luban 配置表。
- 掉落物由客户端 ECS 显示并按单机规则做吸附表现，拾取判定仍由服务端完成；客户端位置不能替代服务端校验。
- 玩家快照中的经验和等级已同步，UI 可继续读取 ECS 的 `PlayerExperience`/`PlayerLevelState`。

### 验证

- 已修改 `OuterMessage.proto` 并运行 Fantasy 协议导出器。
- `dotnet build ECSSurvioursServer/Server/Hotfix/Hotfix.csproj --no-restore`：0 错误、0 警告。
- `dotnet build Assembly-CSharp.csproj --no-restore`：0 错误、0 警告（Unity 自动刷新项目文件后会包含新增 Loot 脚本）。
- 未启动、停止或重启服务端；待 Unity 双客户端验证掉落显示、拾取、金币/经验同步及有/无升级两条结算分支。

## 2026-08-27 - 修复联机掉落物显示与拾取闭环

用户验证时服务端已经打印掉落生成和快照广播，客户端也收到 `Drops=2`，但画面没有经验球/金币，靠近后金币和经验不增加。本次按单机掉落生成、吸附和拾取流程重新核对并修复。

- 服务端 `LootDropHelper` 只保存敌人的地面权威坐标；单机的 `Y - 0.45` 属于视觉偏移，不能混入服务端坐标。
- `EnemyWaveAuthoring` 新增 `NetworkLootPrefabReference` Buffer，把每种敌人预制体上的经验球和金币预制体独立登记，显示系统不再依赖死亡敌人实体的存在时机。
- 客户端 `NetworkLootDisplaySystem` 使用独立注册表，并把掉落模型抬到可见的中心高度；同时保留旧 SubScene 数据的兼容扫描。
- 新增 `NetworkLootAttractionSystem`，复刻单机的吸引半径和吸附速度，只移动视觉实体，不直接修改金币或经验。
- `NetworkLootPickupSender` 与服务端拾取处理统一按 X/Z 水平距离判定；客户端请求增加短暂重试冷却，避免一次时序误差导致永久漏拾取。
- 服务端仍是唯一权威：拾取成功后才删除掉落并增加 `Gold` 或 `Experience`，下一份玩家快照再同步到客户端 ECS/UI。

验证：`Hotfix.csproj` 和 `Assembly-CSharp.csproj` 均构建通过，0 错误、0 警告；未启动、停止或重启服务端。待 Unity 重新烘焙 `EntityScene` 后验证掉落模型可见、吸附、服务端 `[Loot] Picked` 日志以及金币/经验 UI 同步。

## 2026-08-27 - 联机掉落拾取跨客户端表现同步

用户验证发现 B 已吸收掉落物，但 A 视角仍保留原掉落物。本次补上“拾取确认事件”，解决完整快照存在传输间隔而导致的表现延迟。

- 协议新增 `G2C_LootPickedMessage`，服务端成功删除掉落并应用收益后，立即向房间所有 Session 广播掉落 ID 和拾取者 RoomPlayerId。
- 客户端 Handler 只复制事件；`FantasyNetworkEcsBridge` 把事件写入 `NetworkLootPickedEvent` Buffer，不保存对象池消息引用。
- `NetworkLootDisplaySystem` 找到对应掉落显示实体后挂上拾取动画状态，并在动画期间阻止完整快照清理它。
- 新增 `NetworkLootPickupAnimationSystem`，按 RoomPlayerId 找到本地或远端玩家，让掉落物飞向拾取者后销毁，因此 A 能看到 B 拾取的过程。
- 完整 `G2C_LootSnapshotMessage` 没有被删除：它仍然是最终一致性来源，负责处理丢包、迟到消息和断线重连；事件只负责即时表现。
- 切房间/断线时清理 ECS 中未消费的拾取事件，避免上一局表现进入下一局。

验证：重新运行协议导出器；服务端 `Hotfix.csproj` 和 Unity `Assembly-CSharp.csproj` 均构建通过，0 错误、0 警告。未启动、停止或重启服务端。

## 2026-08-27 - 修复掉落拾取同步时序和 ECS Buffer 失效

用户反馈本地拾取时出现 `BufferTypeHandle<NetworkLootDrop>` 失效异常，同时 A 端仍看不到 B 的拾取同步。异常原因是显示系统在 `EntityCommandBuffer.Playback` 完成结构变化后仍读取 `drops.Length`；现在先缓存 `dropCount`，Playback 后不再访问原 DynamicBuffer。

- `NetworkLootDisplaySystem` 处理拾取事件时增加等待日志；事件找不到掉落实体或玩家实体时不会丢弃，下一帧继续尝试。
- 完整掉落快照先删除某个 DropId 时，显示实体不会马上销毁，而是挂上 `NetworkLootMissingSnapshot` 并等待 1 秒，让拾取事件有机会到达。
- 事件到达后移除等待状态、挂载 `NetworkLootPickupAnimation`，由 `NetworkLootPickupAnimationSystem` 按 `RoomPlayerId` 找到本地或远端玩家并播放飞行动画。
- 动画完成后才销毁掉落显示实体；服务端奖励仍只在 `C2G_PickupLootMessageHandler` 中结算，客户端不会通过动画直接改金币或经验。
- 这样 A/B 两端都能看到“掉落物飞向 B”的表现，完整快照继续负责最终一致清理。

验证：`Hotfix.csproj` 和 `Assembly-CSharp.csproj` 均构建通过，0 错误、0 警告；未启动、停止或重启服务端。

## 2026-08-27 - 修复掉落显示系统的跨 Buffer 句柄失效

本地拾取时仍出现 `BufferTypeHandle<NetworkLootDrop>` 失效，原因是显示系统同时持有 `NetworkLootDrop` 和 `NetworkLootPickedEvent` 两个 DynamicBuffer，并在处理事件时修改其中一个。Unity ECS 的安全句柄可能因此让另一个 Buffer 失效。

- `NetworkLootDisplaySystem` 现在在更新开始时把掉落快照和拾取事件复制到临时 `NativeList`。
- 后续处理只读取临时列表，原 ECS Buffer 可以安全清空/写回，不再跨越结构变化保存句柄。
- 修复后的显示清理、拾取动画和完整快照逻辑保持不变。

验证：Unity `Assembly-CSharp.csproj` 重新构建通过，0 错误、0 警告；服务端未启动或停止。

### 2026-08-27 修复补充

- 修复联机掉落显示依赖波次注册表加载顺序的问题；客户端现在直接扫描敌人烘焙的 `EnemyExperienceDropData`，与单机掉落系统使用同一份 `ExpBallPrefab`/`GoldCoinPrefab` 引用。
- 服务端增加掉落生成和快照广播日志，客户端增加快照接收和显示实体生成日志，便于区分“服务端未生成”和“客户端未找到预制体”。
- 结束对局时清理未拾取掉落，拾取处理额外校验 `WaveState`，避免胜利/失败后继续领取上一局掉落。

## 2026-08-27 - 统一联机掉落物吸附范围

- 位置快照新增 `PickupRange` 和 `PickupSpeed`，服务端将每名 `RoomPlayer` 的权威拾取属性随玩家快照广播。
- 客户端 `NetworkPlayerPickupStatsSyncSystem` 按 `RoomPlayerId` 将属性写回本地和远端玩家的 `PlayerExpPickInfo`。
- `NetworkLootAttractionSystem` 从“只吸附本地玩家”改为“本地和远端玩家都可作为视觉目标”，每枚掉落物锁定当前最近的有效玩家，避免多个玩家同时靠近时来回跳转。
- `NetworkLootPickupSender` 仍只由本地玩家发送拾取意图，服务端 `C2G_PickupLootMessageHandler` 继续负责距离和掉落状态的最终校验，远端客户端不能代替其他玩家领取奖励。
- 联机模式下 `PickupRange` 写入本地和远端的 `PlayerExpPickInfo.AttractionRadius`，统一开始吸附的视觉范围；单机 `PickupRadius` 仍保留为最终贴近拾取半径，奖励仍由服务端校验。

### 2026-08-27 修复补充：服务端统一吸附目标

- 仅同步半径仍会受到“本地预测位置”和“远端插值位置”的时间差影响；现在服务端按权威玩家位置和 `PickupRange` 为每枚掉落物选择最近的存活玩家。
- `LootDropState.AttractedRoomPlayerId` 随完整掉落快照广播，所有客户端使用相同的目标 ID 播放吸附，不再各自用画面位置猜测目标。
- 掉落物目标会在服务端每次快照广播时重新计算；目标死亡、离开范围或没有合适玩家时会回到 0，客户端等待下一份权威快照。

验证：协议导出完成；服务端 `Hotfix.csproj` 构建通过。Unity 项目检查时发现 `Assembly-CSharp.dll` 被现有 Unity/编译进程占用，需待 Unity 空闲后重新编译并进行双客户端验收。

## 2026-08-27 - 联机 Boss 通知与状态血条

- `NotifyBridge` 继续使用服务端 `G2C_WaveStateMessage.HasBoss` 判断当前波次是否包含 Boss；普通波次显示“第 X 波次开始”，Boss 波次显示“第 X 波次开始 / 高危Boss出现”。同一房间同一波只显示一次。
- `BossStatusBridge` 新增联机 Boss 查询路径：通过 `NetworkEnemyTag + NetworkEnemyIdentity + BossOneData + NetworkEnemyHealth` 找到远端 Boss，并使用服务端同步的当前/最大生命值刷新 `BossStatusView`。
- 单机 Boss 查询路径保持不变，仍读取 `CharacterCurrentHp`、`CharacterMaxHp` 和 `BossOneData`。
- Boss 从服务端快照中移除或生命值归零后，客户端自动隐藏 BossStatusView；当前 UI 仍展示第一只存活 Boss，后续可扩展为多 Boss 列表。

验证：`Assembly-CSharp.csproj` 构建通过，0 个警告、0 个错误；未启动、停止或重启服务端。待双客户端进入 Boss 波次验收通知、Boss 名称和血条变化。

## 2026-08-27 - 扩展服务端波次配置

- 服务端 `EnemyWaveRule` 现在覆盖单机 `EnemyWaveConfigSO` 的主要字段：普通敌人候选类型及权重、普通敌人数量、Boss 类型与数量、生成间隔、清场等待、波次持续时间、生成距离和场上敌人上限。
- 普通敌人和 Boss 使用独立剩余计数；波次快照的 `RemainingEnemies` 同时统计尚未生成的普通敌人、Boss 和场上存活敌人。
- 普通敌人由服务端按权重选择类型，客户端仍只根据快照中的 `EnemyType` 选择本地预制体表现，不参与生成决策。
- `WaveClearDelay` 改为每波独立配置；提前清场的 2 秒 `WaveSettlementDelay` 仍是全局结算展示延迟。
- 现阶段配置仍写在 `EnemyConstants.Waves`，后续可整体迁移到 Luban 服务端配置表。

验证：`Hotfix.csproj` 构建通过，0 个警告、0 个错误；未启动、停止或重启服务端。

## 2026-08-28 - 波次结算与重开状态修复

- 进入下一波前由服务端调用 `EnemySimulationRunner.ClearRoomLoot`，上一波未拾取的掉落物不再跨波次保留；客户端会通过后续掉落快照清除显示实体。
- 房间全员重开时恢复服务端玩家的 `MoveSpeed`、`PickupRange` 和 `PickupSpeed` 默认值。此前只重置生命、武器和金币，导致上一局属性购买效果残留。
- 商店购买成功后服务端立即免费重抽未锁定的 Item/Weapon 卡，保留锁定卡并广播新的商店状态；客户端不自行随机，继续以服务端快照为准。
- 属性卡选择已有即时广播：若玩家仍有多次属性选择，服务端生成下一组选项；若选择完成，则只关闭属性阶段并打开该玩家商店。
- 联机商店锁定尚未实现。当前只有单机 `PlayerShopSystem` 的锁定状态和 UI 入口，联机点击锁定会被忽略；需要后续增加锁定协议及服务端锁定列表后再接入。

验证：待服务端和 Unity 项目构建，并进行跨波掉落清理、重开属性重置、商店购买免费重抽测试。

## 2026-08-28 - 联机商店锁定

- `.proto` 新增 `C2G_ToggleShopLockRequest`、`G2C_ToggleShopLockResponse`，并为 `ShopCardState` 增加 `IsLocked` 字段；协议已重新导出到客户端和服务端。
- 服务端 `RoomPlayer.LockedShopCardIds` 保存每名玩家自己的锁定卡。锁定请求只提交卡牌下标，服务端通过 Session、商店阶段和当前卡列表校验后切换状态。
- 商店刷新现在只替换未锁定卡，锁定卡保留；购买卡牌时会同时从锁定集合移除，再执行一次免费重抽。
- 商店状态广播和刷新响应都携带每张卡的 `IsLocked`，客户端 UI 直接显示服务端状态；客户端不会本地修改锁定结果。
- `UpgradeShopPanelBridge` 已接入联机锁定请求，并防止重复点击造成并发请求；已确认或商店关闭后不能再锁定。

验证：`Hotfix.csproj` 和 `Assembly-CSharp.csproj` 均构建通过，0 个警告、0 个错误；未启动、停止或重启服务端。

## 2026-08-28 - 属性选择与商店购买后的免费刷新

- 属性卡选择成功后，如果该玩家仍有待选次数，服务端立即生成下一组选项并广播；这相当于免费刷新，不扣金币，也不增加属性刷新费用/次数。
- 商店购买成功后改为一次完整的免费重抽：所有未锁定卡重新生成，锁定卡保留，金币、刷新费用和手动刷新次数不变。
- 购买后的卡牌列表仍由服务端确定性生成并通过商店快照广播，客户端不会自行随机或修改锁定状态。

验证：待服务端和 Unity 项目构建，并测试属性多次选择、商店购买后的免费重抽及锁定卡保留。

## 2026-08-28 - 商店刷新与掉落模块代码整理

- 服务端商店把“保留锁定牌、重建未锁定牌、补足卡位”统一为 `RebuildOptions`，手动刷新和购买后的免费刷新共用同一套规则；请求身份和商店状态校验统一为 `TryGetOpenPlayer`。
- 服务端购买后的自动刷新保持免费语义：不扣金币、不增加手动刷新次数、不改变手动刷新费用；锁定卡 ID 仍由 `RoomPlayer` 独立保存。
- 服务端掉落快照先为每枚掉落计算一次吸附目标，再发送给所有成员，避免按“成员数 × 掉落数”重复计算。
- 服务端掉落删除使用一次 `TryGetValue` 完成查找和移除，避免重复字典访问。
- 客户端掉落显示系统缓存本帧已有显示实体，并按掉落类型各查找一次预制体，移除了事件逐个扫描和同一掉落重复查询。
- 客户端显示系统和拾取动画系统共用 `NetworkLootUtility` 的玩家查找与关联实体销毁逻辑；商店 Bridge 的单机/联机刷新入口和金币写回也进行了合并。
- 未改变协议语义、服务端权威边界、掉落吸附/拾取表现或商店锁定/刷新行为。

验证：`Hotfix.csproj` 与 `Assembly-CSharp.csproj` 构建通过，0 个错误、0 个警告；未启动、停止或重启服务端。
## 2026-08-28 - 大厅与房间 UI 职责拆分

- `LobbyPanel` 负责服务端等待房间列表、按 ID 加入和打开创建弹窗；列表按可配置间隔刷新。
- 新增 `CreateRoomPanel`、`LobbySingleRoom` 和 `TipPanel` 的统一 UI 入口，创建/加入失败显示可读提示。
- `RoomPanel` 只负责房间 ID、人数/准备数、成员准备切换、房主开始和主动离开。
- 新增大厅查询与主动离开协议；服务端按 Session 权威移除成员，房主移交、空房销毁和循环停止复用断线清理。
- 房主不需要准备，服务端开始校验只要求所有非房主成员准备。
- UIManager 增加 Lobby/CreateRoom/Tip 映射，并将 `LobbySingleRoom` 加入 YooAsset 收集配置。

## 2026-08-28 - 游戏内设置与返回主界面

- UIManager 新增 `UiPanelId.Setting`，通过 `SettingPanel` 地址动态加载并缓存到持久化 `GlobalCanvas`。
- GameScene 的 `BtnSetting` 由 `GameSettingsButton` 在运行时自动绑定，点击后打开设置面板；关闭按钮只隐藏面板。
- 设置面板返回主界面时先清理本地/远端玩家及其武器 ECS 实体，再发送已有 `C2G_LeaveRoomRequest`。
- 离房成功、失败或连接已断开时都会清空客户端房间身份和快照，最后由 `MyScenenManager.LoadMainSceneAsync` 返回 `MainScene`。
- 未新增协议或服务端逻辑，复用已有主动离房和断线清理流程。
- 修复返回主界面时过早同步销毁玩家导致延迟 ECB 操作失效的问题：离房响应后等待 `LastPostLateUpdate`，再清理玩家实体。
- 针对 `CharacterDissolveChildInitializationSystem` 的 `BeginInitialization` 延迟 ECB 增加退出闸门，退出期间不再为旧玩家子实体排队新命令；回到主界面后解除闸门，避免下一局本地玩家无法生成。
- 修复缓存复用的设置面板返回按钮状态：重新进入游戏时恢复 `BackToMainButton.interactable`，避免上一次离房后按钮持续灰显。

## 2026-08-28 - YooAsset 模拟构建改为每次重建

- 删除 Editor Simulate 模式的 `SessionState` 构建结果复用逻辑。
- 每次进入 PlayMode 初始化 DefaultPackage、UIPrefab 和 Scene 包时，都会重新执行 `EditorSimulateBuildPipeline` 并使用本次清单。
- 避免新加入的预制体虽然已被 Collector 收集，但运行时仍加载到旧清单而出现 `Location is invalid`。

## 2026-08-29 - 创建房间支持自定义最大人数

- `CreateRoomPanel` 读取 `RoomMaxPlayerInputField`，默认 2 人并校验 1～8 人。
- 创建 RPC 继续复用已有 `MaxPlayerCount` 协议字段，由客户端传入、服务端再次校验。
- `RoomManagerComponent` 统一维护服务端人数边界，创建房间时保存请求通过校验的最大人数。
- 房间列表、加入校验、房间状态广播和房间面板继续读取服务端保存的 `Room.MaxPlayerCount`，多房间人数上限不再写死为 2。
- 未启动服务端；服务端解决方案编译通过，0 个警告、0 个错误。

## 2026-09-01 - 好友与聊天热更新制作方向

- 新增 `Doc/FriendsChat_HotUpdate_Direction.md`，规划第一套正式客户端热更新 Demo：好友聊天系统 1.1。
- 文档明确首包固定边界、`HotUpdate.dll` 候选 UI 逻辑、`UIPrefab` 热更新资源、固定网络数据桥、未读红点规则、发布步骤和双客户端验收清单。
- 本次仅完成方案与文档整理，未迁移脚本、未修改 Fantasy 协议、未改动服务端或现有好友聊天功能。

## 2026-09-01 - YooAsset 整体更新进度状态

- `YooAssetManager` 新增 `UpdateProgress`、`UpdateStage`、`CurrentUpdateProgress` 和 `UpdateProgressChanged`，对外汇总所有资源包的下载阶段、当前包、总字节数、已下载字节数、文件数和整体百分比。
- 汇总按字节数计算，不对不同大小的资源包做简单平均；保留原有 YooAsset 下载回调，旧调用方无需修改。
- `AssetLauncher` 在初始化、版本检查、下载、失败和完成节点更新状态；下载完成后只有在可选热更新 DLL 也加载成功时才报告 `Completed`。
- `GameRuntime.csproj` 构建通过；保留项目现有 UniTask 分析器的 1 条警告，无新增错误。

## 2026-09-01 - 修复 PlayerCore ECS 预制体 GUID 构造

- 修复 `PlayerSpawnAuthoring` 使用 `new EntityPrefabReference(GameObject)` 在 YooAsset 打包编译上下文中找不到重载的问题。
- Baker 现在通过 `AssetDatabase.GetAssetPath` 和 `GUIDFromAssetPath` 显式构造 `EntityPrefabReference(Hash128)`，仍然保留 PlayerCore 的 ECS 预制体烘焙与运行时加载流程。
- 未将 PlayerCore 改为普通 YooAsset GameObject 资源，也未改变角色视觉预制体流程。

## 2026-09-09 - 修复 GameScene 重开时的 SubScene Entity 生命周期崩溃

- 检查 `GameScene.unity` 序列化内容，确认其 SubScene 引用未丢失，仍指向 `Assets/Scenes/MySubScene/EntityScene.unity`。
- Player 日志中的实际崩溃来自 `StraightBulletWeaponSystem`：旧场景的 SubScene 已卸载后，`BeginInitializationEntityCommandBufferSystem` 仍尝试用旧的子弹预制体 Entity 执行 `Instantiate`。
- `UIManager.RestartGameAsync` 现在复用离开场景流程的安全时序：先请求运行时清理、等待 `LastPostLateUpdate`、销毁动态玩家、加载新场景，最后解除清理标记。
- 直线武器改为当前帧 ECB Playback，并在使用 BulletPrefab 前检查 Entity 与 `LocalTransform` 是否仍存在；环绕和领域武器在清理期间也停止运行。
- 尚待在 Editor Play Mode 与 Windows Player 中完整回归验证；本次没有修改 SubScene 文件、YooAsset Collector、协议或服务端。

## 2026-09-09 - 修复联机重开后本地武器、道具与战斗实体残留

- 问题表现：联机全员确认重新开始后，远端玩家会正确移除上一局获得的环绕武器、领域和背包表现；本地玩家却保留旧武器/道具图标和部分实体。
- 根因：服务端重开逻辑已经清空 `RoomPlayer.Weapons` 并恢复初始武器，`NetworkRemoteWeaponDisplaySystem` 也会销毁后重建远端显示；但本地 `NetworkLocalWeaponRuntimeSyncSystem` 只将当前服务端武器写入本地玩家，从不删除不在新快照中的旧组件，`PlayerOwnedCard` 也没有跨局重置。
- 新增以服务端 Wave 生命周期识别新局的本地闸门：仅当同一房间已见胜利/失败结算，随后变为第 1 波进行中时才触发；初次进房不触发，且等待非空初始武器快照避免短暂清空。
- 重置时先完成已跟踪 ECS Job，再销毁本地直线子弹、环绕物、领域，移除旧武器/冷却组件，清空待发送命中与开火意图，并清空 `PlayerOwnedCard` 后按服务端当前初始武器重新登记背包记录。
- 为避免道具属性继续留在本地，首次生成时保存玩家基础生命、移速、拾取与复活状态，重开时恢复；随后仍由位置/生命快照覆盖服务端权威的生命、金币、经验和拾取状态。
- `Assembly-CSharp.csproj` 构建通过，0 error；保留项目既有 `NetworkEnemySnapshot.cs` nullable 警告。待双客户端实际完成“购买 → 结算 → 全员重开”回归。
