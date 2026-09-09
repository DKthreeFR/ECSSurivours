# ECS SurvivorsLike 开发状态

## 联机重开本地武器与道具残留修复（2026-09-09）

- [x] 定位本地/远端表现不一致：服务端重开后会清空 `RoomPlayer.Weapons` 并恢复初始武器；远端显示系统按完整快照销毁旧实体，本地玩家实体则跨局保留，原同步逻辑只添加/覆盖武器，未移除已失效组件和 `PlayerOwnedCard` 记录。
- [x] `NetworkLocalWeaponRuntimeSyncSystem` 现在只在同一房间已见结算状态、随后收到“第 1 波进行中”时认定新局；首次进房不会误触发，并会等待完整初始武器快照后执行清理。
- [x] 新局清理会销毁本地旧直线子弹、环绕物和领域实体，清空命中/开火意图与背包图标记录，移除旧武器/冷却组件，并根据当前服务端快照重新应用初始武器。
- [x] 首次生成时捕获各角色基础生命、移速、拾取和复活状态；联机重开后恢复这些值，避免道具属性残留。`Assembly-CSharp.csproj` 构建通过（0 error；项目既有 1 条 nullable 警告）。
- [ ] 待双客户端回归：两名玩家均购买额外武器与道具后完成对局、全员确认重开，确认本地与远端都只保留初始武器/图标，且新局开场没有旧子弹、领域或环绕物命中日志。

## GameScene 重开与 SubScene 生命周期修复（2026-09-09）

- [x] 核对 `GameScene.unity` 的 `MoonEntityScene`：其 `_SceneAsset` 仍稳定引用 `Assets/Scenes/MySubScene/EntityScene.unity`，GUID 为 `3b82306903565884b9ec14509ac87430`；当前不是序列化引用丢失。
- [x] 根据 Player.log 定位打包崩溃：`StraightBulletWeaponSystem` 使用 `BeginInitializationEntityCommandBufferSystem` 延迟实例化子弹，场景卸载后 ECB 仍引用已销毁的 SubScene 预制体 Entity，最终触发 Burst `ArgumentException`。
- [x] 重开流程现在先进入运行时清理状态，等待 ECB 播放后再清理动态玩家并以 YooAsset 重载 `GameScene`；新场景加载完成后解除清理状态。
- [x] 三种本地武器在清理期停止创建/更新；直线子弹改为当前帧 Playback，并验证子弹预制体 Entity 仍有效后才实例化。
- [ ] 待 Unity Editor 与 Windows Player 回归：完成一局后点击重新开始，确认无 `StraightBulletWeaponSystem`、`EntityCommandBuffer` 或已销毁 Entity 异常；GameScene 的 SubScene 自动加载后再生成玩家与导航网格。

## YooAsset 整体更新进度（2026-09-01）

- [x] `YooAssetManager` 对外提供跨资源包的整体更新状态和 `UpdateProgressChanged` 事件。
- [x] 状态包含初始化/版本检查/准备下载/下载中/完成/失败阶段、当前包名、总/已下载字节数、总/已完成文件数和 `0～1` 整体进度。
- [x] `AssetLauncher` 已接入阶段、失败和完成状态；完成状态包含可选 HybridCLR DLL 加载结果。
- [x] 保留原有 YooAsset 下载回调，未修改 Fantasy 协议和服务端。
- [x] `GameRuntime.csproj` 构建通过；项目原有 UniTask 分析器警告仍存在。
- [ ] 后续新增更新 UI，订阅 `YooAssetManager.UpdateProgressChanged` 显示进度条和阶段文本。

## PlayerCore ECS 预制体打包兼容（2026-09-01）

- [x] 修复 `PlayerSpawnAuthoring.cs` 中 `GameObject` 到 `EntityPrefabReference` 的构造错误。
- [x] 通过 Asset GUID 显式构造 ECS 预制体引用，兼容 YooAsset 打包触发的编译上下文。
- [ ] 在 Unity 中重新烘焙 `EntityScene`，再执行 YooAsset 打包验证 PlayerCore 引用有效。

## 计划：好友与聊天客户端热更新 Demo（2026-09-01）

- [x] 明确第一套热更新目标为“好友聊天系统 1.1”：在线排序、未读红点、聊天打开后清除未读与更新后的 UI 资源。
- [x] 明确固定首包边界：YooAsset/HybridCLR 启动、UIManager 基础接口、Fantasy 协议与 Handler、FantasyNetworkManager、服务端逻辑和 ECS 核心不迁移。
- [x] 明确热更新边界：FriendsPart 的纯 UI 表现与交互编排迁入 `HotUpdate.dll`；面板、好友项、聊天行和红点资源放入 `UIPrefab` 包。
- [x] 编写完整制作方向、数据流、发布和验收清单：`Doc/FriendsChat_HotUpdate_Direction.md`。
- [ ] 后续开始实施时：将 `Code` 包纳入更新清单，建立固定 Friends 数据桥和 HotUpdate 稳定入口，再逐步迁移 FriendsPart UI 代码。

## V1 大厅、房间与离房流程整理

- [x] 客户端网络请求统一复用当前 Session 有效性检查。
- [x] 创建/加入房间统一复用 RoomPlayer 初始化逻辑，兼容 Fantasy 对象池复用。
- [x] RoomPanel 的广播刷新与缓存快照恢复使用同一套 UI 更新方法。
- [x] 大厅、创建房间、房间面板的按钮监听均可精确解绑，避免重复绑定和误删监听。
- [x] 房间广播直接使用服务端权威状态，未修改协议和状态规则。
- [x] 客户端与服务端编译通过，0 警告、0 错误。
- [ ] Unity 双客户端回归大厅创建/加入、准备、房主开始、角色选择、进入游戏、主动离房和再次创建房间。

## V1 联机掉落物与经验结算

- [x] 服务端新增独立 `Loot` 模块和 `LootDrop` Fantasy Entity，按敌人死亡位置生成经验/金币掉落。
- [x] 新增 `G2C_LootSnapshotMessage`、`LootDropState` 和 `C2G_PickupLootMessage` 协议，并完成导出。
- [x] 服务端按 Session、房间、存活状态和服务端距离校验拾取；非法拾取不会增加金币或经验。
- [x] 金币只通过拾取掉落增加；重新开始/正式开始时仍重置为每名玩家 50 金币。
- [x] 服务端经验阈值升级并累计 `PendingUpgradeSelections`，同步等级、经验和下一阈值。
- [x] 客户端新增 Loot 快照 Handler、ECS Bridge、掉落显示系统和拾取发送器。
- [x] 联机身份有效时停用单机掉落生成、拾取和本地升级系统，避免重复结算。
- [x] 波次结算复用现有独立玩家流程：无待升级次数直接进入商店，有待升级次数才显示属性面板。
- [ ] Unity 双客户端验证敌人死亡后两端显示相同掉落，任一玩家拾取后两端同时移除。
- [ ] Unity 验证金币、经验和升级次数同步；验证本波无升级时跳过属性面板。

当前边界：掉落值暂时位于服务端 `LootConstants`，后续迁移 Luban；客户端暂未加入吸附动画，服务端仍是唯一拾取判定方。

补充修复：客户端掉落预制体改为直接读取敌人烘焙的 `EnemyExperienceDropData`，不再依赖波次注册表的加载先后；服务端和客户端均增加低频掉落诊断日志，结束对局会清理剩余掉落。

## V0 单机角色与武器选择闭环

- [x] MainScene 单机开始按钮改为先加载 `CharacterSelectScene`，不再直接进入 `GameScene`。
- [x] `UIManager` 将 `CharacterAndWeaponSelectPanel` 作为动态面板加载到持久化 `GlobalCanvas`；场景中的同名对象只用于编辑预览，运行时不会与动态面板重叠。
- [x] 选择面板按配置动态创建角色和武器 Slot，默认选中各自第一项，使用 `IPointerClickHandler` 切换 `BeSelected` 状态。
- [x] 新增 `SinglePlayerSelectionState` 保存本次跨场景临时选择；它不是存档，也不涉及网络玩家 ID。
- [x] `PlayerSpawnAuthoring` 将可选角色预制体和三种武器卡烘焙成 ECS Buffer；`PlayerSpawnSystem` 读取选择结果后生成对应角色，并用所选武器替换角色预制体的默认初始武器。
- [x] `EntityScene` 与选择面板均已配置 `Player`、`PlayerTwo` 和领域、环绕、直线三种武器卡。
- [x] `CharacterSelectScene` 已登记到 YooAsset `Scene` 包，场景管理器可按 `CharacterSelectScene` 地址加载。
- [x] 已补齐新脚本的 Unity `.meta` 文件；Unity 下次导入会为其建立稳定资源记录。
- [ ] Unity 验收：Unity 自动刷新 C# 工程文件后先确认无编译错误；再验证单机进入选择场景、默认选择、切换两个角色与三种武器、点击开始后的角色模型和武器表现，并确认 HUD、相机、输入、波次和敌人逻辑不回归。

## V1 本地预测回滚平滑校正

- [x] 校正误差改为比较“服务端位置重放未确认输入后的目标位置”，避免把网络延迟误判为预测错误。
- [x] 小误差只确认快照，不硬写本地玩家位置，减少频繁微小回拉。
- [x] 大误差仍执行服务端权威校正，但改为短时间平滑靠拢，降低画面抽动。
- [x] 平滑参数只影响客户端表现，不改变服务端固定 Tick、移动速度和协议。
- [ ] 双客户端持续移动、频繁转向、短暂卡顿后验证本地位置没有明显抽动且能重新收敛。

## V0 初始武器卡牌配置化

- [x] `PlayerAuthoring` 新增 `InitialWeaponCard` Inspector 字段，可直接拖入 `Assets/SO/LevelUpCard/WeaponCard` 下的武器卡。
- [x] Baker 根据武器卡的 `WeaponDefinition` 类型生成直线、环绕或领域武器对应的 ECS 组件。
- [x] 武器数值和子弹/领域预制体继续由卡牌引用的 `WeaponDefinitionSO` 提供，不再在 Baker 中固定选择 `CircleBulletWeapon`。
- [x] `Player.prefab` 和 `EntityScene` 默认填入 `CircleBulletWeapon.asset`，保持现有单机默认玩法不变。
- [x] 校正默认卡牌资源引用，`InitialWeaponCard` 指向 `.asset` 资源 GUID，而不是脚本 GUID。
- [ ] Unity 重新烘焙 SubScene 后，分别拖入三种武器卡验证初始武器组件和运行时表现。

## V1联机敌人同步第一阶段

- [x] 新增服务端 `Enemy` Entity，保存服务端生成的 `EnemyId`、敌人类型、位置和旋转。
- [x] 新增服务端 `Enemy` 模块配置、生成循环和房间敌人快照广播。
- [x] 新增 `G2C_EnemySnapshotMessage`/`EnemyState` 协议并完成客户端、服务端代码导出。
- [x] Unity 客户端接收并缓存服务端敌人快照，校验当前 Session 和 Room。
- [x] 联机身份有效时停用客户端本地 `EnemyWaveSystem` 和旧 `EnemySpawnSystem`，单机逻辑保持不变。
- [x] 复用 `EnemyWaveConfigSO` 烘焙 `EnemyType -> ECS Prefab` 注册表，但不再使用它决定联机生成时机。
- [x] 新增 `NetworkEnemySpawnSystem`，按服务端 `EnemyId` 创建、更新和清理远端 ECS 敌人实体。
- [x] 远端敌人移除本地 `EnemyTag`、攻击和物理组件，当前阶段只作为显示实体，不参与客户端本地战斗。
- [x] 为 `NetworkEnemySpawnSystem` 补充按执行流程排列的中文教学注释。
- [ ] Unity 双客户端验证服务端日志出现敌人生成，客户端 Console 收到相同的敌人数量和快照。
- [ ] Unity 双客户端验证 `EnemyType` 正确映射普通、远程和 Boss 三种敌人预制体。

当前边界：本阶段已完成“服务端生成 -> 快照广播 -> 客户端缓存 -> ECS 敌人显示实体创建”，并已接入服务端敌人移动、客户端显示插值和敌人生命快照；敌人掉落和完整波次切换仍未完成。

## V1联机敌人服务端移动

- [x] 服务端 Enemy Tick 在广播前更新每个 Playing 房间的敌人位置和朝向。
- [x] 每个房间的敌人只查找本房间成员，房间之间的敌人目标和生成计时器互不干扰。
- [x] 服务端按敌人类型计算移动：普通敌人与 Boss 持续追向玩家，远程敌人保持 `StoppingDistance=5` 并在过近时后退。
- [x] 修正联机敌人显示高度：服务端继续保存脚底地面坐标，客户端创建和更新远端敌人时补回 `1.02` 的模型中心高度，避免敌人卡入地面。
- [x] 联机敌人客户端改为在 10Hz 服务端快照之间做位置和旋转插值，避免远端敌人一顿一顿地跳动。
- [x] 服务端增加敌人与玩家、敌人与敌人之间的水平分离规则，避免无 Unity PhysicsCollider 时实体重叠。
- [x] 复用 `G2C_EnemySnapshotMessage` 广播移动后的权威位置，不新增重复协议。
- [ ] Unity 双客户端验证敌人从出生点向本房间玩家移动，且两个客户端看到的方向一致。

## V1 联机敌人攻击与玩家生命同步

- [x] 对照单机攻击链路拆分服务端规则：普通敌人接触攻击、远程敌人定向子弹、Boss 接触攻击和环形弹幕。
- [x] 新增服务端 `EnemyAttackSimulation`，在敌人固定 Tick 中执行攻击冷却、目标选择、子弹飞行和命中。
- [x] 服务端玩家 `RoomPlayer` 保存 `MaxHp`、`CurrentHp` 和 `IsDead`；死亡玩家停止移动且不再重复受伤。
- [x] `PlayerPositionState` 增加服务端权威生命字段，复用已有玩家位置快照广播生命状态。
- [x] 客户端新增 `NetworkPlayerHealthSyncSystem`，将本地/远端玩家生命和死亡标记应用到 ECS。
- [x] 服务端 `Entity`、`Hotfix` 和 Unity `Assembly-CSharp` 构建通过，均为 0 警告、0 错误。
- [ ] 启动服务端后用双客户端验证普通敌人接触伤害、远程子弹命中、Boss 接触/弹幕伤害和死亡快照。

当前边界：敌人攻击的最终伤害和命中由服务端计算；客户端仍可独立播放敌人攻击视觉，但不能提交玩家生命值。复活、队友倒地/救援和整局失败状态暂不在本轮接入。

## YooAsset 编辑器模拟构建与退出清理

- [x] 模拟构建按工程、包名、构建目标和 `Assets` 依赖指纹缓存，资源未变化时复用同一编辑器会话中的模拟包结果。
- [x] 缓存目录缺失、模拟清单不完整或资源依赖指纹变化时自动重新构建，避免长期使用过期 SubScene/Prefab 清单。
- [x] PlayMode 退出时等待已初始化资源包执行 `DestroyPackageAsync`，再销毁 YooAsset 总驱动。
- [x] 退出清理额外等待两帧并执行 `Resources.UnloadUnusedAssets`，降低重复进入 PlayMode 和 ParrelSync 多编辑器测试时的文件占用竞争。
- [x] 保留 `ResetForNewRuntime` 同步兜底，兼容 Domain Reload 开启和关闭。
- [ ] 在 Unity 中连续进入/退出 PlayMode，并同时启动原工程与 ParrelSync 克隆工程，确认第二次启动复用缓存且无 `EditorSimulateBuildPipeline` 文件占用错误。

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
当前阶段：V1 Fantasy 双人房间联机
阶段状态：房间联机与服务端位置快照链路已验收，正在完成客户端移动同步
下一阶段：V2 账号持久化与同步增强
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

- [x] 创建 Fantasy Server 工程
- [x] Unity 接入 Fantasy.Unity
- [x] 定义并导出 Outer 协议
- [ ] 创建和加入房间
- [ ] 房间准备和开始
- [ ] 双人玩家输入同步
- [ ] 服务端玩家实体
- [x] 服务端快照
- [ ] 本地玩家预测校正与输入重放（代码已接入，待双客户端行为验收）
- [x] 远端玩家位置与移动朝向插值
- [ ] 服务端敌人和战斗权威
- [ ] 联机调试面板

### V1 当前分阶段进度

这里记录大模块内部的实际进度。上面的“待完成模块”只有在整个模块验收完成后才勾选，因此“创建和加入房间”在创建与加入都完成前保持未勾选。

- [x] KCP 客户端连接、心跳和 Play Mode 重连稳定性验收
- [x] 最小 `C2G_TestRequest/G2C_TestResponse` RPC 往返验收
- [x] 创建房间 Outer 协议定义与客户端/服务端代码导出
- [x] 服务端创建房间最小内存模型：`RoomManagerComponent`、`Room`、`RoomPlayer`
- [x] 服务端创建房间参数校验与 `RoomId/PlayerId` 分配逻辑
- [x] 停止服务端后重新构建 `Main` 并启动包含最新房间 DLL 的服务端
- [x] Unity 客户端通过按钮发送创建房间 RPC
- [x] Unity 客户端读取创建结果，确认响应 `ErrorCode=0`
- [x] 加入房间协议定义与客户端/服务端代码导出
- [x] 停止服务端后重新构建 `Main`，使运行进程使用最新 opcode
- [x] 加入房间服务端 Handler 和内存成员登记逻辑
- [x] Unity 客户端加入房间测试调用
- [x] 创建房间端到端验收
- [x] 加入房间端到端验收：Unity Console 收到加入响应且 `ErrorCode=0`
- [x] 准备状态协议 `C2G_ReadyMessage` 定义与客户端/服务端代码导出
- [x] 准备状态服务端 Handler 和内存状态更新
- [x] 准备状态测试场景调用与服务端日志验证
- [x] `G2C_RoomStateMessage` 房间状态广播协议定义与客户端/服务端代码导出
- [x] 服务端构造并广播房间状态：创建、加入、准备状态变化都会推送给房间成员；当前成员全部准备即可进入可开始状态，不要求达到人数上限
- [x] Unity 客户端接收并在 `RoomPanel` 测试日志显示房间状态
- [x] Unity Play Mode 验证两个客户端收到相同的房间成员和准备状态
- [x] 开始游戏协议 `C2G_StartRoomRequest/G2C_StartRoomResponse` 定义与代码导出
- [x] 服务端开始游戏权限与准备状态校验 Handler
- [x] Unity 客户端开始按钮调用与服务端状态切换验收
- [x] 开始后加载正式 `GameScene` 的客户端入口接入
- [x] `FantasyNetworkManager` 改为单例并跨场景持久化
- [x] 新增 `MyScenenManager` 统一封装客户端场景加载
- [x] MainScene 开始按钮改为通过 `MyScenenManager` 加载 `GameScene`
- [x] `GlobalCanvas` 改为持久化 UI 根节点，动态面板统一挂载到其下
- [x] `UIManager` 注册并管理 MainScene 的 `MainPanel`
- [x] `RoomPanel` 预制体接入 `UIManager` 懒加载，MainPanel 双人按钮可打开房间面板
- [x] 进入 `GameScene` 前后由 `UIManager` 隐藏大厅和房间面板
- [x] Unity Play Mode 验证 MainScene 双人按钮、RoomPanel 创建/加入和进入 GameScene 后 UI 隐藏
- [x] Play Mode 验证切换场景后 Session、心跳和两个客户端场景状态
- [x] 新增 `NetworkPlayerIdentity` ECS 单例，复制服务端确认的 `RoomId/RoomPlayerId`
- [x] 将当前房间临时身份统一命名为 `RoomPlayerId`，与未来全局 `AccountId` 区分
- [x] 确定未来房主身份同时区分 `OwnerAccountId` 与 `OwnerRoomPlayerId`，暂不直接替换当前字段
- [x] 新增 `NetworkRoomPlayer` ECS 组件，将当前房间身份绑定到本地玩家实体
- [x] 在 Unity Play Mode 验证本地玩家实体收到有效 `RoomId/RoomPlayerId`，断线后变为无效
- [x] Unity Play Mode 验证进入房间后 ECS 网络身份从无效变为有效，断线后清零
- [x] 建立当前本地网络玩家身份与 ECS 玩家实体的绑定
- [x] 复用 `G2C_RoomStateMessage` 保存进入游戏时的房间成员快照
- [x] 将房间成员快照复制到 ECS DynamicBuffer，并区分本地/远端成员
- [x] 生成网络架构可视化文档 `Doc/NetworkArchitecture.html`，包含完整流程、逐行调用链、快照转换和对应代码
- [x] 设计并实现远端房间成员的 ECS 玩家实体（待 Unity 双客户端 Play Mode 验证）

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

## V1远端玩家 ECS 实体生成

- [x] 保留 `PlayerSpawnRequest` 和 `PrefabLoadResult`，让本地与远端玩家复用同一个已烘焙 ECS 玩家预制体。
- [x] 新增 `FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs`，根据 `NetworkRoomMember` DynamicBuffer 中的远端成员生成 ECS 玩家实体。
- [x] 远端实体移除 `PlayerTag`，添加 `RemotePlayerTag` 和 `NetworkRoomPlayer`，避免破坏现有本地玩家单例系统。
- [x] 远端实体按 `RoomPlayerId` 去重，并在成员离开、断线或房间身份失效时清理其 `LinkedEntityGroup`。
- [x] `PlayerSpawnSystem.DestroyRuntimePlayers` 同时清理本地和远端运行时玩家，避免重开对局残留实体。
- [x] 更新 `Doc/NetworkArchitecture.html`，补充成员快照到远端 ECS 实体的第五阶段流程。
- [ ] 在 Unity 双客户端 Play Mode 验证一个 `LocalPlayerTag` 和一个 `RemotePlayerTag` 实体、位置偏移以及断线清理。

当前边界：本阶段只验证远端实体的生命周期和网络身份。远端移动、输入、动画、受击和战斗同步属于下一阶段，不能把“实体已生成”误认为“多人玩法已完成”。

## V1位置同步协议与服务端状态准备

- [x] 在 `OuterMessage.proto` 中新增 `C2G_PlayerInputMessage`，只发送移动方向和 `InputTick`，不接受客户端自报 `RoomPlayerId` 或最终坐标。
- [x] 在 `OuterMessage.proto` 中新增 `G2C_PlayerSnapshotMessage` 和 `PlayerPositionState`，为服务端 Tick、玩家位置和已处理输入序号预留快照契约。
- [x] 运行协议导出器，生成客户端和服务端两侧的消息、Opcode 和发送辅助代码。
- [x] 为服务端 `RoomPlayer` 增加权威位置和 `LastProcessedInputTick` 字段。
- [x] 服务端 `Entity`、`Hotfix` 和 Unity `Assembly-CSharp` 静态构建验证通过。
- [x] 编写 `C2G_PlayerInputMessageHandler`，从当前 `Session` 反查 `RoomPlayer` 并验证输入。
- [x] 服务端保存最新输入方向和 `LastReceivedInputTick`，区分“已收到输入”和“已处理输入”。
- [x] 增加服务端固定 Tick 移动模拟，读取玩家输入并更新服务端权威位置。
- [x] 增加 Movement 模块的房间位置快照广播；服务端每个固定 Tick 计算完成后向房间成员发送 `G2C_PlayerSnapshotMessage`。
- [x] Unity `Movement` 模块接收位置快照并复制为 `FantasyNetworkManager.PlayerPositions`，再由 ECS Bridge 进入位置 Buffer。
- [x] 新增 `FantasyNetworkPlayerInputSender`，读取本地 `CharacterMoveDirection` 并以 30Hz 调用生成的 `C2G_PlayerInputMessage` 发送辅助方法。
- [x] `FantasyNetworkEcsBridge` 将 `PlayerPositions` 复制为 `NetworkPlayerPosition` DynamicBuffer，避免 ECS 直接读取网络对象。
- [x] `NetworkRemotePlayerPositionSyncSystem` 按 `RoomPlayerId` 将位置快照应用到 `RemotePlayerTag` 的 `LocalTransform`。
- [x] 远端生成和位置快照显示统一补偿 `Player.prefab` 的 1.02 米模型中心高度，避免服务端地面坐标将远端模型压入地面。
- [x] 为每个远端实体保存前后两份服务端位置，并按 30Hz 快照间隔进行客户端显示插值。
- [x] 远端朝向由相邻权威位置快照的 X/Z 位移推导，并与位置共用同一插值区间；静止时保留最后一次朝向。
- [ ] Unity 双客户端验证远端移动和转向从逐帧跳变变为平滑过渡；确认本地玩家仍保持即时本地移动。
- [x] Unity 双客户端验证通过：客户端已发送本地输入，服务端已接收输入，双方均能看到对方的服务端快照位置移动。
- [x] 增加本地输入 Tick、预测输入缓存和服务端确认观察。
- [x] 根据服务端权威位置执行本地状态校正和未确认输入重放；待双客户端持续移动、停止、反向和半速输入验收。

教学边界：本阶段已经完成“服务端模拟 -> 客户端接收 -> ECS 远端实体位置与朝向插值显示”，并接入本地输入确认、权威位置校正和未确认输入重放代码，当前等待双客户端行为验收。朝向当前由权威移动位移推导，因此只适用于“面朝移动方向”的角色；未来独立瞄准、攻击或击退朝向必须在快照协议中新增服务端权威字段。当前回滚采用与服务端最新输入状态模型匹配的连续输入样本重放，不代表严格逐条指令回滚。

## V1本地预测输入缓存与服务端确认观察

- [x] 新增 `Assets/Scripts/FantasyNetScripts/Movement/NetworkLocalInputHistory.cs`，按 `InputTick` 保存最近发送的移动方向。
- [x] `FantasyNetworkPlayerInputSender` 在调用生成的 `C2G_PlayerInputMessage` 辅助方法时，同时把相同的 `InputTick/MoveX/MoveZ` 写入输入历史。
- [x] `FantasyNetworkManager` 从本地 `RoomPlayerId` 对应的位置快照读取 `LastProcessedInputTick`，删除服务端已经确认的输入记录。
- [x] 增加低频 `[FantasyNetPrediction] 输入确认观察` 日志，显示 `ServerTick`、确认输入序号、移除数量和剩余未确认输入数量。
- [x] 断线、换房、重新进入 Play Mode 时清理输入历史，避免旧房间输入进入新房间。
- [x] 使用服务端位置计算本地预测误差，并在误差超过阈值时回滚本地 X/Z 位置。
- [x] 从服务端权威位置重新应用尚未确认的输入；重放复用服务端单位圆裁剪规则和 30Hz、5单位/秒移动参数。

## V1本地预测校正与输入重放

- [x] 新增 `Assets/Scripts/FantasyNetScripts/Movement/NetworkLocalPlayerPredictionState.cs`，定义本地预测状态和 `NetworkLocalInput` DynamicBuffer。
- [x] 新增 `Assets/Scripts/FantasyNetScripts/Movement/NetworkLocalPlayerPredictionSystem.cs`，只查询 `LocalPlayerTag`，不会覆盖远端玩家。
- [x] 每个新的服务端 `ServerTick` 最多处理一次，避免同一快照在多个渲染帧中重复回滚和重复重放。
- [x] 本地 X/Z 误差超过 `0.1` 时，先回滚到服务端权威位置，再按未确认输入重放；Y 保留本地表现层高度。
- [x] 重放前清零 `PhysicsVelocity.Linear`，避免旧物理速度在回滚后额外推进一次。
- [x] 重放朝向根据最后一条非零输入更新；停止输入时不强行改变朝向。
- [ ] Unity 双客户端验证持续移动、停止、反向移动和摇杆半速输入时，本地位置不会持续漂移或明显抖动。

实现边界：当前服务端 `RoomPlayer` 只保存最新输入方向，`LastProcessedInputTick` 可能跳过中间序号。因此本地重放把缓存中的未确认输入视为 30Hz 输入样本，并严格复用服务端的输入裁剪规则；这适合当前 V1 的连续移动状态。未来需要离散技能、跳跃或严格逐条输入回滚时，应把服务端改为有序输入队列或按服务端 Tick 编号处理。

本阶段的“确认”表示客户端已经知道服务端快照中的确认号，并据此移除已确认输入；当误差超过阈值时，预测系统才会执行权威位置校正和未确认输入重放。由于服务端当前只保存最新输入方向，输入确认可能跳过中间序号，因此当前闭环适用于连续移动状态，严格逐条指令回滚仍是后续工作。

## 服务端模块目录规范

- [x] 服务端实体数据按领域放在 `ECSSurvioursServer/Server/Entity/<Module>/`，例如房间和房间成员放在 `Entity/Room`。
- [x] 服务端业务 Handler 和扩展逻辑按领域放在 `ECSSurvioursServer/Server/Hotfix/<Module>/`；房间生命周期放在 `Hotfix/Room`，玩家输入放在 `Hotfix/PlayerInput`。
- [x] 协议源统一放在 `Tools/NetworkProtocol`，导出代码继续放在各自的 `Generate/NetworkProtocol`，不手工修改生成文件。
- [x] 新增服务端移动模拟、Tick 和位置广播时，单独建立 `Server/Hotfix/Movement/` 模块，不继续堆入房间或玩家输入文件夹。

目录职责原则：`Entity` 保存服务端权威数据，`Hotfix` 保存可迭代的业务处理和系统，`Generate` 只保存导出器生成代码。一个文件只负责一个明确模块，跨模块调用通过简短的服务端方法或扩展方法完成。

## 项目级模块边界规范

- [x] 新功能先确定业务归属，再创建对应模块目录；不因为已有目录方便就放入职责不相关的模块。
- [x] 同一模块内部继续按数据、协议适配、Handler、System 等职责拆分脚本；单个脚本不承担多个领域的核心职责。
- [x] 房间模块只负责房间生命周期、成员登记和房间规则；玩家输入、移动模拟、战斗同步等分别归入自己的模块。
- [x] 跨模块调用只依赖公开的窄接口、扩展方法或纯数据，不直接访问另一个模块的内部实现。
- [x] 生成协议代码、服务端实体数据、服务端业务逻辑、Unity 网络桥接和 Unity ECS 玩法代码保持独立目录。
- [x] 每次新增或移动模块代码时，同步检查 `Development_Status.md`、`Development_Log.md` 和必要的架构文档。

执行检查：提交代码前确认“文件所在目录是否表达了它的业务职责”“是否可以单独说明这个脚本的唯一责任”“是否错误依赖了其他模块的内部细节”。

## V1服务端权威敌人生命与受伤验证

- [x] 扩展 `OuterMessage.proto` 的 `EnemyState`：服务端敌人快照现在包含 `MaxHp` 和 `CurrentHp`。
- [x] 新增 `C2G_EnemyHitMessage` 单向攻击意图协议；客户端只提交 `EnemyId`，不提交最终伤害值。
- [x] 运行协议导出器，更新服务端和 Unity 的生成消息、Opcode 与 Session 发送辅助方法。
- [x] 服务端 `Enemy` 保存按类型初始化的最大生命值与当前生命值；普通、远程、Boss 当前分别为 30、20、100 HP。
- [x] 新增 `Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs`，通过 `Session -> RoomPlayer -> Room` 反查攻击者，并验证房间状态、目标归属、目标存活和服务端水平攻击距离。
- [x] 服务端固定使用 `EnemyConstants.HitDamage=10` 计算伤害；同一玩家在同一个服务端 Tick 对同一个敌人最多接受一次命中，避免最基础的重复刷包，同时允许范围武器命中多个目标。
- [x] 敌人死亡后立即从服务端 `Room.Enemies` 移除并释放；下一份完整敌人快照不再包含该 `EnemyId`，客户端自动清理对应网络敌人 ECS 实体。
- [x] Unity 的 `NetworkEnemySnapshot`、ECS `NetworkEnemyState` Buffer 和 `NetworkEnemyHealth` 组件同步服务端 HP，暂为后续血条与受击表现提供纯数据。
- [x] 新增 `FantasyNetScripts/Combat/NetworkEnemyHitSender.cs`：该脚本已从临时 H 键验证入口升级为 ECS 武器命中意图的 Fantasy 发送适配器。
- [x] 已运行 `dotnet build Server.sln --no-restore`：`Entity`、`Hotfix` 编译成功；`Main` 因用户正在运行的服务端锁定 `Main.dll` 不能覆写，停止服务端后需要再完整构建验证。
- [ ] Unity 双客户端验收：使用正式武器命中网络敌人，服务端记录 `Hit accepted`，每 10 点扣血；达到 0 后记录 `Enemy killed`，双方在下一份敌人快照后同时移除该敌人。

教学边界：这一步验证的是“客户端意图 -> 服务端验证与扣血 -> 快照同步 -> ECS 删除”的权威闭环，并不是最终武器系统。H 键没有本地受击预测、攻击动画、掉落或血条；它不会影响单机模式。正式武器接入时，只会替换“谁调用 `C2G_EnemyHitMessage`”这一入口，服务端验证和快照回写边界保持不变。

## V1服务端固定 Tick 移动模拟

- [x] 新增 `Server/Entity/Movement/MovementSimulationState.cs`，保存 Movement 模块自己的定时器 ID、服务端 Tick 和诊断 Tick。
- [x] 新增 `Server/Hotfix/Movement/MovementConstants.cs`，集中保存当前固定 Tick、移动速度和 Tick 时间步长参数。
- [x] 新增 `Server/Hotfix/Movement/PlayerMovementSimulationRunner.cs`，由 Fantasy Scene 的 `TimerComponent.Net.RepeatedTimer` 驱动固定 Tick。
- [x] 固定 Tick 读取 `RoomPlayer.InputMoveX/InputMoveZ`，更新 `PositionX/PositionZ`，并把 `LastReceivedInputTick` 写入 `LastProcessedInputTick`。
- [x] 使用 Fantasy Scene 定时器提供稳定的单步 Tick；后续如需处理服务器严重卡顿，再单独设计追赶策略。
- [x] 广播 `G2C_PlayerSnapshotMessage`，让客户端看到服务端权威位置。
- [x] 新增 `Assets/Scripts/FantasyNetScripts/Movement/G2C_PlayerSnapshotMessageHandler.cs`，校验 `RoomId` 后交给网络管理器。
- [x] 新增 `NetworkPlayerPositionSnapshot`，复制位置和 `LastProcessedInputTick`，避免长期保存对象池消息。

当前边界：服务端已经能独立计算并广播权威位置；客户端已将位置快照复制进 ECS Buffer，并按 `RoomPlayerId` 插值显示远端实体。本地预测校正和未确认输入重放代码已经接入，仍需双客户端行为验收，因此本阶段不代表严格逐条指令回滚已经完成。

- [x] 为 Movement 状态、移动常量、固定 Tick 运行器和 PlayerInput Handler 补充面向初学者的逐段注释，解释定时器、输入校验和位移公式的原因。

## V1断线生命周期

- [x] 新增服务端 `SessionRoomLifecycleSystem : DestroySystem<Session>`，将 Fantasy 的 `Session.Dispose()` 生命周期接入 Room 模块。
- [x] `RoomPlayer` 保存创建时绑定的 `SessionId` 纯值；断线回调不再读取已失效的 `EntityReference<Session>`。
- [x] 断线时按 `SessionId -> RoomId -> RoomPlayer` 删除成员索引和 `RoomPlayer` 实体，重复断线通知保持幂等。
- [x] 若房间还有成员，服务端重新广播成员快照；客户端据此清理离开的远端 ECS 玩家实体。
- [x] 房间状态 Handler 直接更新 `FantasyNetworkManager`，不再依赖可见的 `RoomPanel`；进入 GameScene 后隐藏的 UI 也不会阻断断线成员快照。
- [x] 若断线者是房主且房间仍存在，将现存成员提升为临时房主，避免等待状态的房间无法继续开始。
- [x] 最后一名成员断线时，销毁 `Room` 实体；当前 Scene 没有任何 Playing 房间时注销 Movement 的 30Hz `RepeatedTimer`。
- [x] 服务端 `Main.csproj` 构建通过，0 警告、0 错误。
- [ ] 由 Unity 双客户端验证：一端断线后另一端收到少一人的成员快照；两端断线后日志出现 `Fixed Tick timer stopped` 且不再持续输出 Movement 日志。

当前 V1 规则：进行中房间的一名成员断线后，剩余成员仍暂时留在房间，移动时钟也继续运行。这只是断线资源清理规则，不是最终的“对局胜负/重连”规则；后续需要按玩法决定单人继续、立刻结束还是允许重连。

- [x] 本地断线联调将 Fantasy 服务端 `idleTimeout` 设为 10 秒，`idleInterval` 保持 5 秒；停止 Unity Play Mode 后预计 10 到 15 秒进入服务端断线清理。
- [x] 修复 `MovementSimulationState` 被创建为独立根实体、导致停止流程无法通过 `Scene.GetComponent` 找回 TimerId 的问题；它现在作为 Gate Scene 组件创建和销毁。

## V1 Play Mode 重启后的旧房间状态隔离

- [x] `FantasyNetworkManager` 增加当前 Session 身份校验，旧连接的延迟回调不能修改新连接状态。
- [x] 房间广播必须同时匹配当前 `RoomId`、当前 `RoomPlayerId` 和成员快照，旧房间的 `RoomState=Playing` 不会触发新一轮 GameScene 加载。
- [x] `RoomPanel` 保留边界防御校验，避免未来其他调用方绕过消息 Handler 直接应用过期房间状态。
- [x] 创建、加入和开始房间的服务端 RPC 成功路径先调用 `reply()` 确认身份/状态，再广播房间状态，避免客户端在收到 RoomId 前误判合法首条广播。
- [x] 修复 Fantasy Entity 对象池复用导致新建 `Room` 继承上一局 `PlayingState` 的问题；创建房间时显式重置 `Room` 和 `RoomPlayer` 的全部业务字段。

说明：停止 Play Mode 后服务端仍需等待 `idleTimeout` 和下一次 `idleInterval` 才能销毁旧 Session，因此旧房间短时间存在是正常的资源清理延迟；但旧房间残留本身不应让新 Session 创建的房间直接进入 Playing。客户端现在只接受当前连接、当前房间和当前临时成员身份全部匹配的广播。

## V1网络与移动同步代码瘦身

- [x] 将 `FantasyNetworkEcsBridge` 创建的多个网络状态实体合并为一个 ECS 数据容器实体；连接、身份、成员、位置和预测组件/Buffer 类型保持不变，现有 ECS 查询无需修改。
- [x] 将 Bridge 中只用于日志节流的多组布尔/游标字段压缩为连接、身份、成员三个签名值；位置 Buffer 使用精确的房间/Tick/有效性游标去重，避免哈希碰撞影响同步。
- [x] 删除没有调用方的 `FantasyNetworkManager.PendingLocalInputCount`，输入历史仍由 `CopyPendingInputs` 提供给预测重放系统。
- [x] 房间 `TrySetReady` 和 `TryStartRoom` 复用统一的 `TryGetRoomPlayer` Session 身份查询，减少重复遍历和重复鉴权代码。
- [x] 房间状态广播直接使用 `Room.WaitingState`、`Room.ReadyState` 和 `Room.PlayingState`，删除重复的状态常量。
- [x] 保留当前功能边界：协议字段、生成代码、KCP 连接、心跳、房间创建/加入/准备/开始、断线清理、服务端固定 Tick、远端插值、本地预测回滚均未改变。
- [x] 新增和调整的网络桥接、房间扩展代码保留面向初学者的注释，解释 ECS 状态容器、签名字段和 Session 反查的意义。
- [x] 服务端 `Server.sln` 构建通过：0 警告、0 错误。
- [ ] 在 Unity Editor 验证本轮改动：创建/加入/准备/开始、双客户端移动与旋转同步、本地预测校正、断线清理，以及重复进入 PlayMode 后新房间不继承旧状态。

瘦身原则：本轮只删除重复状态和没有调用方的接口，不合并协议快照数据、不删除 Session/Room 身份校验、不把网络对象放入 ECS，也不修改服务端权威移动规则。后续若继续优化，应先用 Unity 双客户端回归测试证明行为不变，再考虑日志开关、输入快照分配和场景退出资源释放等独立问题。

- [x] 清除房间状态重复写入：`G2C_RoomStateMessageHandler` 负责把服务端状态写入 `FantasyNetworkManager`，`RoomPanel` 只负责 UI 显示、准备状态展示和场景切换。
- [ ] Unity 验证房间广播、断线成员更新和进入 GameScene 后的远端实体清理没有回归。

## V1网络命名简化

- [x] 将网络管理器常用状态简化为 `RoomId`、`RoomPlayerId`、`RoomState`、`RoomMembers`、`PlayerPositions` 和 `ServerTick`。
- [x] 将常用操作简化为 `SetIdentity`、`SetMembers`、`SetState`、`SetPositions`、`RecordInput` 和 `CopyPendingInputs`。
- [x] 缩短管理器内部生命周期方法名，并保留 Fantasy 连接回调的原语义名称。
- [x] `FantasyNetworkEcsBridge` 的序列化字段使用 `FormerlySerializedAs("connectionTest")`，保留已有场景引用。
- [x] 同步更新 `Doc/NetworkArchitecture.html` 中的当前代码示例；未修改任何生成协议类型。
- [ ] Unity 重新导入脚本后验证 Inspector 中网络管理器、ECS Bridge 和 RoomPanel 引用没有丢失。

## V1正式武器命中意图适配

- [x] 新增 `FantasyNetScripts/Combat/NetworkEnemyHitIntent`，由网络层为本地玩家添加命中意图 Buffer。
- [x] 移除临时 `H` 键最近目标测试入口；`NetworkEnemyHitSender` 现在只负责读取 ECS 命中意图并发送 `C2G_EnemyHitMessage`。
- [x] 直线子弹、环绕武器和领域武器同时识别单机 `EnemyTag` 与网络 `NetworkEnemyTag`。
- [x] 单机敌人继续写入 `DamageThisFrame`，联机敌人只写入 `EnemyId` 意图，不在客户端修改权威生命值。
- [x] 远端敌人保留 `PhysicsCollider`，使用零速度运动学 `PhysicsMass`/`PhysicsVelocity`，让本地武器可以检测它、又不会被本地物理推动。
- [x] 服务端同一玩家同一服务端 Tick 对同一个 `EnemyId` 去重，同时允许范围武器在一个 Tick 命中多个不同敌人。
- [x] 未修改 `.proto` 和生成协议代码，因此本次不需要运行协议导出器。
- [x] Unity 双客户端验证正式武器自动命中网络敌人：服务端权威扣血、HP 快照和死亡清理均正常。

本阶段的职责边界：武器负责“客户端看到碰撞并提出攻击意图”，Fantasy Session 负责发送，服务端负责判断目标归属、距离和实际伤害；客户端收到下一份敌人快照后才表现 HP 变化或实体删除。这样单机逻辑不受网络代码改变，网络客户端也不能伪造伤害值。

## V1命中发送器生命周期

- [x] `FantasyNetworkManager` 在 `Awake` 和 Play Mode 重登记入口都会执行 `EnsureInput`。
- [x] `EnsureInput` 运行时补齐 `FantasyNetworkPlayerInputSender` 与 `NetworkEnemyHitSender`；无需手动添加到场景、玩家或敌人预制体。
- [x] Unity 进入联机对局验证：客户端输出命中意图发送日志，服务端输出 `Hit accepted`，敌人快照中的 HP 随后下降。

## V1联机 Circle 武器触发修正

- [x] 远端敌人改为运动学物理体：保留零速度 `PhysicsVelocity` 以参与 TriggerEvent 计算，使用无限质量 `PhysicsMass` 防止本地物理推挤。
- [x] Circle 武器与网络敌人的重叠可以进入 `CircleBulletAttackJob -> NetworkEnemyHitIntent -> NetworkEnemyHitSender` 链路。
- [x] Unity 双客户端验证：客户端命中意图日志、服务端 `Hit accepted` 日志、敌人 HP 快照和死亡移除完整闭环均已确认。

## V1联机角色与武器选择

- [x] 房间状态从两段扩展为三段：`Waiting(0)` 大厅、`Selecting(1)` 角色/武器选择、`Playing(2)` 正式对局。
- [x] 新增 `C2G_SelectLoadoutRequest` RPC 和 `C2G_SetLoadoutReadyMessage`，并已通过协议导出器生成服务端、Unity 的消息类与 Session 辅助方法。
- [x] `RoomPlayerState` 和客户端/ECS 成员快照包含 `CharacterId`、`WeaponId`、`IsLoadoutReady`，选择结果可跨场景保存。
- [x] 服务端 `LoadoutCatalog` 白名单校验角色和武器稳定 ID；客户端提交的 ID 不在目录中会被拒绝，服务器不读取 Unity 的 SO 或 Prefab。
- [x] 房主在大厅点击开始时，仅在所有大厅成员已准备后推进到 `Selecting`；进入选择阶段时服务端清空上一局可能遗留的配置和选择准备状态。
- [x] 普通成员提交角色/武器后使用 `BtnReady` 确认；修改配置会自动取消自己的选择准备。
- [x] 房主在选择阶段点击 `BtnStart` 时，服务端先检查每位成员都有有效配置且所有非房主成员已确认；检查通过后同一业务操作把房主标为确认并切换到 `Playing`。
- [x] 角色选择面板在 RPC 往返期间锁定开始/准备按钮，避免双击产生并发配置请求；进入 `GameScene` 或返回 `MainScene` 时，持久化 UI 根节点会统一隐藏该面板。
- [x] 角色与武器 Slot 额外保存其在 Inspector 原始列表中的下标；即使列表存在空引用，点击也不会因动态创建时跳过空项而提交错误配置。
- [x] 修复 `PlayerSpawnSystem` 中 `SystemAPI.TryGetSingletonEntity` 被静态辅助方法调用导致的 ECS Source Generator 编译错误；本地角色和武器解析方法已改为系统实例方法。
- [x] `CharacterAndWeaponSelectPanel` 已根据房主身份显示 `BtnStart` 或 `BtnReady`；普通成员通过房间广播进入 GameScene，不依赖已隐藏的 `RoomPanel`。
- [x] `PlayerAuthoring.CharacterId` 已显式写入 `Player.prefab=Player`、`PlayerTwo.prefab=PlayerTwo`，避免 Unity 新增字段未序列化时两个预制体意外使用同一默认 ID。
- [x] 新增 `PlayerPrefabLoadSystem`：GameScene 为全部候选角色建立 `CharacterId -> ECS PrefabRoot` 异步加载映射；本地和远端玩家都按服务端确认的 `CharacterId` 实例化对应角色，而不是按客户端列表下标或固定默认预制体。
- [x] 本地初始武器覆盖逻辑现在优先读取服务端确认的 `WeaponId`；单机仍回退到 `SinglePlayerSelectionState`，不改变单机选择闭环。
- [x] Unity 双客户端验收：大厅全员准备后进入选择场景；成员选择并准备；房主在成员未准备时收到拒绝、成员全准备后成功开始；双方在 GameScene 看到与自己/对方选择一致的角色外观和本地初始武器。

远端玩家的武器表现映射已补齐：客户端按服务端广播的 `WeaponId` 创建纯显示武器实体，不让远端玩家进入本地攻击输入和伤害系统。下一步先做 Unity 双客户端回归验收。

## V1远端玩家武器表现同步

- [x] 新增 `Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs`，按服务端成员快照中的 `WeaponId` 查找已烘焙的 `PlayerWeaponOption`。
- [x] 远端玩家生成时添加 `NetworkRemoteWeaponDisplay` 状态；显示系统只实例化对应的武器/子弹表现预制体并挂到远端玩家。
- [x] 远端显示实体移除武器运行时组件、Physics 组件和销毁标记，不带 `PlayerTag`，因此不会启动本地攻击、伤害、移动或碰撞逻辑。
- [x] 显示实体加入远端玩家的 `LinkedEntityGroup`，断线或换房清理远端玩家时一并销毁。
- [x] 未修改 `.proto`、服务端 Handler 或生成协议代码；复用已同步的 `WeaponId`。
- [ ] Unity Editor 回归验证：两个客户端选择不同武器后，双方能看到对应远端武器，且远端武器不会自动攻击或产生本地伤害。
- [x] 修复 `NetworkRemoteWeaponDisplaySystem` 保存 ECB 延迟实体导致的 `EntityManager.Exists(Index=-1)` 异常：查询阶段只收集待创建项，离开查询后立即实例化，并对所有实体存在性检查增加延迟实体保护。
- [x] 按照单机表现边界修正远端显示：领域武器创建一个 Parent 跟随实体，环绕武器按 `OrbitCount` 创建多个网络专用环绕实体；环绕实体不再依赖远端玩家的本地 `CircleBulletWeapon`，由网络系统独立更新位置和旋转。
- [x] 直线武器不再把攻击时才生成的 `BulletPrefab` 当作常驻武器模型；在攻击事件同步协议完成前，远端只记录 `WeaponId`，不会显示停在玩家面前的假子弹。
- [x] 新增 `C2G_WeaponFireMessage`/`G2C_WeaponFireMessage`：本地直线武器上弹时发送方向意图，服务端校验当前成员武器后用服务端玩家位置广播开火事件。
- [x] 远端客户端收到开火事件后，通过 ECS Buffer 实例化无碰撞视觉子弹，复用 `MoveBulletSystem` 飞行，并用独立生命周期系统清理，不会重复造成伤害。
- [x] 新增 `NetworkRemoteWeaponDisplayEntity` Buffer 记录一把武器的全部显示实体，武器更换、断线和换房时可以完整清理，不再只追踪环绕武器的第一个实体。
- [ ] 仍需 Unity 双客户端回归：确认远端环绕物会跟随玩家移动并旋转、领域实体跟随玩家、远端直线子弹按服务端事件飞行。
- [ ] 后续将同一开火事件边界扩展到需要远端飞行表现的其他武器，并继续把伤害判定留在服务端。

教学要点：网络协议传的是稳定 ID，不传 Unity 预制体、SO 或列表下标。服务器只把 ID 作为受控业务数据保存和广播；客户端在自己的 ECS 映射中把 ID 解析为可加载的表现预制体。这使客户端资源结构变化不会改变服务器规则，也避免“两个客户端角色列表排序不同”导致的错误角色生成。

## V1网络怪物模块阶段性瘦身

- [x] 客户端 `NetworkEnemySpawnSystem` 按职责拆分为快照 ID 构建、过期实体清理、已有实体更新、新实体创建和运动学物理配置；保留 RoomId 校验、完整快照删除语义、LinkedEntityGroup 销毁、插值和武器触发所需的 Physics 组件。
- [x] 统一网络敌人插值初始化逻辑，血量更新集中到 `SetHealth`，避免已有敌人和兼容旧预制体分支重复构造相同组件。
- [x] 服务端 `EnemyConstants` 增加统一的 `TickIntervalSeconds`，生成计时和移动步长不再重复进行毫秒到秒的换算；不改变 10Hz 固定 Tick 行为。
- [x] `EnemySnapshotBroadcastHelper` 将 Enemy 实体到协议状态的字段复制集中到 `CreateState`，消息对象池的 `Create/Send/Dispose` 生命周期保持不变。
- [x] `NetworkEnemyHitSender` 复用命中去重集合，减少每次命中意图发送的临时分配；单机敌人、网络敌人识别和服务端权威伤害逻辑不变。
- [x] 未修改 `.proto`、Opcode、OuterMessage 或任何协议生成代码，本轮没有运行协议导出器。
- [x] 服务端 `Entity` 和 `Hotfix` 项目构建通过：0 警告、0 错误。
- [ ] 仍需在 Unity Editor 回归验证：双客户端怪物生成、位置/旋转插值、Circle 武器命中、HP/死亡清理、断线停止循环，以及不同房间独立波次。

## V1网络学习文档

- [x] 新增 `Doc/NetworkLoadoutGuide.html`：从大厅准备、角色/武器选择、协议 RPC、服务端房间状态机、场景切换到 ECS 本地/远端玩家生成的完整流程，内嵌当前完整源码快照。
- [x] 新增 `Doc/NetworkEnemyGuide.html`：从服务端固定 Tick、敌人实体和完整快照，到 Unity 纯值网络层、ECS Bridge、实体生命周期、插值、攻击意图、服务端权威扣血和死亡清理的完整流程，内嵌当前完整源码快照。
- [x] 两份文档都明确区分客户端表现、服务端权威和 ECS 边界，并解释为什么网络消息对象不能直接进入 ECS。

## V1网络学习文档逐行执行版

- [x] 重建 `Doc/NetworkLoadoutGuide.html`：每个流程节点都链接到当前工作区真实文件的具体行号。
- [x] 文档按“UI 点击 -> 稳定 ID -> Fantasy RPC -> 服务端 Session/RoomPlayer -> 白名单 -> 广播 -> NetworkManager 纯值快照 -> ECS Baker/生成系统 -> 远端武器显示”展开执行顺序。
- [x] 参与角色/武器选择和生成链路的 21 个客户端、协议和服务端文件均以内嵌、带行号的完整源码提供，不再只有关键代码摘要。
- [x] 增加单机、联机大厅、角色选择、服务端权威、广播、ECS 映射、远端武器和验收日志章节，并解释每一步的输入、输出和不负责的内容。
- [x] 新增 `Doc/GenerateNetworkLoadoutGuide.ps1`，源码行号变化后可以重新生成 HTML，避免教程行号长期失真。
- [x] 重建 `Doc/NetworkEnemyGuide.html` 为同样的逐行执行版，覆盖服务端固定 Tick、Enemy Entity、完整快照、NetworkManager、ECS Bridge、敌人生成/清理/插值、武器命中意图、服务端扣血和死亡。
- [x] 新增 `Doc/GenerateNetworkEnemyGuide.ps1`，内嵌当前网络怪物链路的完整源码并自动生成行号锚点。

## V1网络怪物可读性瘦身第二轮

- [x] 删除 `NetworkEnemyPositionSyncSystem` 中没有任何逻辑的空 `OnCreate`，系统行为不变。
- [x] `NetworkEnemySpawnSystem` 的快照 ID 收集和预制体注册表查找改用直接遍历，去掉无意义的下标变量和重复索引访问。
- [x] 保留 `NetworkEnemySpawnSystem` 的职责方法拆分，因为清理、更新、创建、插值和物理配置分别代表不同的生命周期职责，继续合并会降低可读性。
- [x] 验证 Fantasy Handler 的 `FTask` 约定：`FTask.CompletedTask` 返回的是 `FTaskCompleted`，不能直接替代 `async FTask`；相关改动已恢复，避免框架契约被破坏。
- [x] 服务端 `Entity` 和 `Hotfix` 构建通过：0 警告、0 错误。
- [ ] Unity Editor 仍需回归编译并测试怪物生成、插值、命中、死亡和断线清理。
- [x] 修复 `NetworkEnemySpawnSystem.CleanupObsoleteEnemies` 使用 `SystemAPI.Query` 时缺少 `ref SystemState` 参数导致的 `SGSG0002`；只补齐 Source Generator 所需的 ECS 上下文，清理逻辑不变。

## V1远端武器表现稳定性修复（2026-08-26）

- [x] 修复 `NetworkRemoteWeaponFireDisplaySystem` 在 `EntityManager.Instantiate` 后继续使用旧 `DynamicBuffer`，导致 `BufferTypeHandle<NetworkRemoteWeaponFire>` 被结构变化失效的问题。
- [x] 开火事件和 `PlayerWeaponOption` 配置现在先复制到 `NativeList`；网络事件 Buffer 先清空，实体实例化完成后重新获取 Buffer，仅写回暂时无法解析的事件。
- [x] 修复异常导致同一开火事件无法移除、下一帧反复生成子弹，最终远端直线子弹连成红色激光的问题。
- [x] 远端领域显示与单机 `AreaBulletWeaponSystem` 对齐：本地位置使用 `(0, -0.5, 0)`，并使用服务端确认的 `AttackRange` 写入 ECS `LocalTransform.Scale`。
- [x] 远端领域仍移除攻击和物理组件，只负责显示；预制体自身的扁平材质和抬高设置继续由烘焙后的 Transform 保留。
- [x] `Assembly-CSharp.csproj` 构建通过：0 警告、0 错误；未启动或停止服务端，未修改协议生成代码。
- [x] 新增网络专用远端子弹命中检测：用 `PhysicsWorldSingleton.OverlapSphere` 查询本地/网络敌人，只销毁远端视觉子弹，不写伤害、不发送命中意图。
- [ ] 待 Unity 双客户端回归：领域大小和本地一致、环绕武器正常跟随/旋转、直线子弹按间隔逐枚飞行、Console 不再出现 `ObjectDisposedException`。

## V1网络武器表现代码整理（2026-08-26）

- [x] 新增 `NetworkWeaponEcsUtility`，统一远端武器实体的安全存在判断、组件移除和组件覆盖/添加，删除显示系统与开火系统中的重复分支。
- [x] `NetworkRemoteWeaponDisplaySystem` 将远端显示实体的公共组件清理集中到 `RemoveDisplayComponents`，领域、环绕的组件设置统一使用 `SetOrAdd`。
- [x] `NetworkRemoteWeaponFireDisplaySystem` 将远端子弹的公共组件清理集中到 `RemoveBulletComponents`，保留 Buffer 复制、结构变化隔离和事件重试行为。
- [x] 删除开火处理器中未使用的 Unity 引用；未修改协议、消息字段、服务端 Handler、伤害判定或三种武器的表现规则。
- [x] `Assembly-CSharp.csproj` 构建通过：0 警告、0 错误。

## V1网络武器表现逐步执行教程（2026-08-26）

- [x] 新增 `Doc/NetworkWeaponSyncGuide.html`：以 19 个可切换步骤讲解 WeaponId 选择、ECS Baker、本地开火意图、Fantasy C2G/G2C、服务端校验与广播、NetworkManager、ECS Bridge、远端 Area/Circle/Straight 表现、子弹移动、碰敌销毁和生命周期清理。
- [x] 每一步同时展示“发生什么、为什么这样设计、当前边界、停下来想一想”和当前工作区真实代码行号；右侧代码片段与底部完整源码使用同一份读取结果生成。
- [x] 页面支持上一/下一阶段、左侧步骤导航、进度条、“标记本步骤已理解”、浏览器本地学习进度和键盘左右键切换。
- [x] 新增 `Doc/GenerateNetworkWeaponSyncGuide.ps1`，协议或网络武器代码变更后可重新生成教程；当前生成器使用 PowerShell 7 运行：`pwsh -NoProfile -File Doc/GenerateNetworkWeaponSyncGuide.ps1`。
- [x] 页面生成成功：19 个步骤、16 个完整源码文件、4,885 行带行号代码；本次只新增学习文档，没有修改运行时网络逻辑。

## V1不同初始武器的服务端伤害（2026-08-26）

- [x] `C2G_EnemyHitMessage` 增加 `WeaponId`，客户端命中意图现在携带 `EnemyId + WeaponId`，不携带客户端可伪造的伤害值。
- [x] `NetworkEnemyHitIntent`、直线/环绕/领域三种武器命中路径都写入当前稳定 `WeaponId`；发送器调用生成的 `C2G_EnemyHitMessage(enemyId, weaponId)`。
- [x] 服务端 `LoadoutCatalog.GetAttackDamage` 增加初始武器权威伤害目录：直线 50、环绕 50、领域 100，与当前 Unity Definition SO 基础值对应。
- [x] `C2G_EnemyHitMessageHandler` 校验消息武器 ID 必须等于当前 `RoomPlayer.WeaponId`，再从服务端目录查询伤害；武器不一致或未知时拒绝命中。
- [x] 服务端命中日志增加 `WeaponId`、`Damage`，便于双客户端验收不同武器伤害。
- [x] 协议导出器已运行，客户端和服务端生成代码均包含 `C2G_EnemyHitMessage.WeaponId` 及新的发送辅助方法。
- [x] `Hotfix.csproj` 和 `Assembly-CSharp.csproj` 构建通过；Unity 工程仅有既有 `UNT0006` 分析器警告，无错误。
- [ ] 待 Unity 双客户端验证：选择不同初始武器攻击同一网络敌人，服务端日志显示对应伤害，双方 HP 快照和死亡结果一致。

## V1按武器规则校验服务端命中距离（2026-08-26）

- [x] 保留服务端距离校验，防止客户端只凭 `EnemyId + WeaponId` 伪造跨地图、隔墙或超远距离命中。
- [x] `LoadoutCatalog.GetAttackRange` 按当前武器返回服务端合法中心距离：直线 7、环绕 3、领域 3；数值对应当前客户端检测/攻击半径并包含基础碰撞体边缘近似。
- [x] `C2G_EnemyHitMessageHandler` 在武器身份校验后查询该武器范围，再使用服务端权威玩家/敌人坐标判断命中；拒绝日志现在包含 `WeaponId` 和 `Range`。
- [x] 删除不再使用的统一 `EnemyConstants.HitRange`，避免所有武器共用 2.5 的旧规则。
- [x] `Hotfix.csproj` 和 `Assembly-CSharp.csproj` 构建通过，0 错误。
- [ ] 待 Unity 双客户端验证：领域/环绕近距离命中、直线 7 范围内命中，以及超出对应范围时服务端拒绝。

安全检查：已逐行确认 `C2G_EnemyHitMessageHandler` 的扣血语句位于所有拒绝条件之后；距离使用 `distanceSquared <= attackRange * attackRange`，边界距离等于 Range 时有效。所有 `Weapon mismatch`、`Unknown weapon`、`Target not found`、重复 Tick 和 `Out of range` 分支都会在扣血前返回，被拒绝的命中不会修改 `Enemy.CurrentHp`。

## V1联机玩家生命与死亡流程修正（2026-08-26）

- [x] 服务端玩家生命快照继续复用 `G2C_PlayerSnapshotMessage`，客户端通过 `FantasyNetworkEcsBridge -> NetworkPlayerPosition -> NetworkPlayerHealthSyncSystem` 写入本地 ECS 的 `CharacterCurrentHp`、`CharacterMaxHp` 和 `CharacterDead`。
- [x] `PlayerStatusBridge` 无需区分单机/联机，仍读取本地 `PlayerTag` 的 `CharacterCurrentHp`；因此网络 HP 更新会自动刷新现有 HUD 血条。
- [x] 联机玩家加入 `NetworkRoomPlayer` 后跳过本地 `PlayerRespawnSystem`，避免客户端自己的复活计时器覆盖服务端死亡状态。
- [x] `NetworkPlayerIdentityBindingSystem` 仅在网络身份有效时添加 `NetworkRoomPlayer`，离线/断线时移除；单机玩家因此仍保留原有本地复活流程。
- [x] 网络死亡时清空移动方向、物理速度、命中意图和开火意图，并启用本地 `PlayerGameOver`；现有 `RestartPanelBridge` 负责显示失败面板。
- [x] 沿用单机死亡生命周期：玩家根实体不立即销毁；`CharacterDeathSystem` 移除 `PhysicsCollider`，`CharacterDead` 让移动和武器系统停止，实体保留给失败、复活或后续救援逻辑使用。
- [x] 环绕武器触发 Job 增加拥有者 `CharacterDead` 检查，避免玩家死亡后残留环绕实体继续写入伤害或发送命中意图。
- [x] `NetworkEnemyHitSender` 和 `NetworkWeaponFireSender` 在真正发送前再次检查 `CharacterDead`，覆盖死亡快照与 MonoBehaviour `Update` 同帧时的排队事件。
- [x] 修复 `CircleBulletWeapon.cs` 中 `deadLookup` 重复声明/缺少声明造成的 Unity 编译错误。
- [x] `Assembly-CSharp.csproj` 构建通过：0 警告、0 错误。
- [ ] 待 Unity 双客户端验收：受伤后双方血条同步下降；HP 为 0 后本地玩家停止移动/攻击并显示失败面板；服务端不再收到该玩家新的攻击意图；玩家实体保留但不再造成游戏逻辑影响。

## V1联机玩家3秒复活（2026-08-26）

- [x] `PlayerPositionState` 新增 `RespawnTicksRemaining`，由服务端快照传递复活倒计时；协议已重新运行 Fantasy 导出器，客户端和服务端生成代码一致。
- [x] 服务端玩家死亡后写入 `PlayerHealthConstants.RespawnDelaySeconds=3f` 对应的 90 个固定 Tick；倒计时完全由服务端维护，客户端不能自行判定复活。
- [x] 服务端倒计时归零后恢复 `IsDead=false`、满 HP 和出生位置，并广播下一份存活快照。
- [x] 客户端 `PlayerDeathPanelBridge` 复用现有 DeathPanel 文本显示“复活倒计时”，单机继续读取原有 `PlayerRespawnState`。
- [x] 客户端收到存活快照后重置消融进度、关闭死亡处理标记、恢复保存的 `PhysicsCollider` 和攻击状态；本地/远端玩家的视觉表现都能重新出现。
- [x] 联机玩家不再启用 `PlayerGameOver`，因此 3 秒死亡等待显示 DeathPanel，复活后自动隐藏；RestartPanel 仍保留给真正的波次胜利/失败流程。
- [x] `Assembly-CSharp.csproj` 构建通过；服务端 Entity 与 Main 构建通过，Hotfix 首次构建遇到正在使用的 DLL 文件锁，随后由 Main 依赖构建成功。
- [ ] 待 Unity 双客户端验收：死亡消融、倒计时 3/2/1、复活后血条回满、模型重新显示、碰撞恢复、移动和武器重新工作；同时确认服务端打印 `Player respawned`。
- [x] 修正本地玩家刚实例化时可能尚未挂载 `NetworkRoomPlayer` 的时序：生命同步系统现在可用 `NetworkPlayerIdentity` 直接兜底应用本地快照。
- [x] 视觉表现增加显式 LinkedEntityGroup 子实体启用/禁用；死亡时确保模型隐藏，复活时确保模型和消融值恢复。

当前边界：复活位置暂使用服务端记录的原点出生位；队友救援、复活次数和死亡期间观战尚未加入。后续若增加这些规则，仍必须由服务端扩展权威状态，客户端只显示结果。

## V1联机玩家死亡表现与 HUD 定位修复（2026-08-26）

- [x] `PlayerStatusBridge` 和 `PlayerDeathPanelBridge` 统一查询 `LocalPlayerTag`，不再用可能同时匹配预制体/远端实例的 `PlayerTag` 单例查询。
- [x] 网络死亡视觉现在通过 `DisableRendering` 关闭玩家根实体和 `LinkedEntityGroup` 子实体的渲染；实体本身保留，继续接收服务端复活快照。
- [x] 复活时移除 `DisableRendering`，清零消融值并恢复可见；不会破坏 ECS 玩家实体、网络身份或本地 HUD 查询。
- [x] `NetworkPlayerHealthSyncSystem` 延后到死亡处理系统之后执行，确保服务端死亡状态覆盖本地旧状态。
- [x] `Assembly-CSharp.csproj` 构建通过：0 警告、0 错误。
- [ ] 待 Unity 双客户端验证：服务端 HP 变化后血条更新；死亡时模型隐藏并显示 DeathPanel；3 秒后模型恢复、血条回满、DeathPanel 隐藏。

## V1联机死亡玩家远端表现与敌人换目标修复（2026-08-26）

- [x] 服务端 `EnemySimulationRunner` 的移动目标选择改为只查找存活玩家；房间所有玩家死亡时敌人保持当前位置，不再追踪死亡玩家。
- [x] 服务端敌人与玩家的重叠分离跳过死亡玩家，避免死亡玩家位置继续作为敌人的物理占位点。
- [x] 远端生命视觉职责已合并进 `NetworkPlayerHealthSyncSystem`，按远端 `RoomPlayerId` 应用服务端 `CurrentHp/IsDead`，并隐藏或恢复远端玩家根实体及其子实体渲染；已删除重复的 `NetworkRemotePlayerHealthVisualSystem`。
- [x] 远端死亡实体不会销毁，仍保留网络身份以接收服务端复活快照；复活时移除渲染禁用标记并重新显示。
- [x] `Assembly-CSharp.csproj`、服务端 `Hotfix.csproj` 构建通过：0 警告、0 错误。
- [x] 双客户端验证通过：A 死亡后 B 视角 A 消失；敌人转而追踪 B；A 复活后两端都恢复显示且敌人重新按距离选择目标。

## V1远端玩家死亡视觉二次修复（2026-08-26）

- [x] 远端生命视觉系统查询改为只依赖 `RemotePlayerTag + NetworkRoomPlayer`，不再因角色预制体缺少某个生命组件而整条查询失效。
- [x] 远端快照按 `RoomPlayerId` 更新可用的 HP/死亡组件，并覆盖根实体和完整渲染层级。
- [x] 渲染隐藏同时支持 `LinkedEntityGroup` 和没有该 Buffer 时的 `Child` 层级；存在 LinkedEntityGroup 时不重复遍历，避免同一 ECB 重复添加组件。
- [x] Unity 客户端和服务端构建均通过：0 警告、0 错误。
- [x] 双客户端确认通过：A 死亡后 B 视角模型消失，A 复活后 B 视角模型恢复。

## V1敌人攻击与玩家死亡复活同步瘦身（2026-08-26）

- [x] 客户端删除重复的 `NetworkRemotePlayerHealthVisualSystem`，将本地/远端 HP、死亡标记、停止攻击、碰撞恢复和视觉隐藏统一到 `NetworkPlayerHealthSyncSystem`。
- [x] 客户端生命同步查询只依赖 `NetworkRoomPlayer`，生命组件改为运行时按存在性更新，保留不同角色预制体的兼容性。
- [x] 客户端统一一套 `LinkedEntityGroup + Child` 去重遍历，删除两个系统各自维护的渲染递归代码。
- [x] 服务端新增 `EnemyTargeting`，移动追踪和敌人攻击共用“最近存活玩家”查询，删除重复目标选择算法。
- [x] 生命同步诊断日志改为只记录本地玩家状态变化，删除多玩家共用日志字段造成的重复输出。
- [x] 保留必要的权威边界：服务端仍负责伤害、死亡、复活倒计时和目标选择；客户端只应用快照和表现，不改变协议。
- [x] Unity 客户端和服务端 Hotfix 构建通过：0 警告、0 错误。
- [ ] 待 Unity 回归：近战/远程/Boss 伤害、远端死亡隐藏、3 秒复活、复活后碰撞/攻击恢复。

## V1本地玩家死亡时武器表现同步（2026-08-26）

- [x] 修复本地玩家死亡后领域/环绕武器仍留在场景中的问题。
- [x] `NetworkPlayerHealthSyncSystem` 现在同时处理玩家引用的 `CircleBulletWeaponOrbitReference` 和 `AreaBulletWeaponReference`，死亡时隐藏武器实体，复活时恢复显示。
- [x] 玩家死亡时清理由该玩家发射、仍在飞行的本地直线子弹；远端视觉子弹的 `StraightBulletData.Owner` 为 `Entity.Null`，不会被误删。
- [x] 不销毁玩家实体和常驻武器实体，只切换渲染状态；这样服务端复活快照到达后可以恢复同一套 ECS 对象。
- [x] `Assembly-CSharp.csproj` 构建通过，0 错误。
- [ ] 待 Unity 验收：领域、环绕和直线武器分别在本地死亡时隐藏/清理，3 秒复活后重新显示并跟随玩家；单机死亡复活逻辑不受影响。

## V1网络战斗与玩家生命周期逐行教程（2026-08-26）

- [x] 新增 `Doc/NetworkCombatLifecycleGuide.html`，覆盖客户端命中意图、服务端权威伤害、敌人攻击玩家、死亡快照、远端实体移除、本地实体保留、武器隐藏/清理和服务端复活全流程。
- [x] 新增 `Doc/GenerateNetworkCombatLifecycleGuide.ps1`，从当前工作区实时读取真实源码和行号生成页面。
- [x] 教程包含 17 个可切换步骤、20 个完整源码文件、每步解释/设计原因/思考题/边界提示，以及底部可展开的完整代码。
- [x] 页面明确区分“死亡隐藏”和“成员离开后的实体销毁”：死亡保留 `RoomPlayerId` 等状态等待复活，成员快照移除后才清理远端玩家 Entity。
- [x] 页面明确区分敌人死亡移除、玩家死亡隐藏、远端直线子弹表现清理和本地常驻武器复活恢复。
- [x] 生成器运行成功：17 steps、20 complete source files。

## V1远程敌人投射物显示同步（2026-08-26）

- [x] 修复远程敌人子弹“服务端能命中玩家、客户端看不到飞行表现”的问题。
- [x] `G2C_EnemySnapshotMessage` 新增 `EnemyProjectileState` 列表；协议已通过 Fantasy 导出器同步生成到客户端和服务端。
- [x] 服务端 `EnemySnapshotBroadcastHelper` 将当前房间仍存在的 `EnemyProjectile` 位置、速度、来源敌人 ID 加入完整敌人快照。
- [x] 客户端 `FantasyNetworkManager -> FantasyNetworkEcsBridge` 增加投射物纯值快照和 ECS `NetworkEnemyProjectileState` Buffer。
- [x] 新增 `FantasyNetScripts/Enemy/NetworkEnemyProjectileDisplaySystem.cs`：按来源敌人类型找到本地远程敌人/Boss 子弹 Prefab，创建纯显示实体，并在两份服务端快照之间插值。
- [x] 远程显示子弹移除本地伤害、碰撞、单机销毁和攻击组件，只负责渲染；服务端仍是唯一伤害判定方。
- [x] 下一份快照中不再存在的投射物 ID 会被客户端清理，覆盖命中玩家、目标死亡和服务端生命周期结束。
- [x] `Hotfix.csproj` 与 `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。
- [ ] 待 Unity 双客户端验证：远程敌人和 Boss 弹幕能看到飞行、方向和销毁；玩家受伤结果仍与服务端日志一致。

补充修复：`NetworkEnemyProjectileDisplaySystem.cs` 已加入 `using Unity.Scenes;`，解决 `SceneSystemGroup` 类型找不到的编译错误；客户端构建重新通过。

## V1远程敌人投射物插值修复（2026-08-26）

- [x] 修复投射物插值每帧被同一份快照重置的问题。
- [x] `NetworkEnemyProjectileDisplay` 增加 `TargetServerTick`，同一个服务端 Tick 只更新一次目标位置。
- [x] 新快照到达时从当前实际显示位置开始插值，避免从旧目标位置重新开始造成回跳。
- [x] 保留服务端投射物位置/速度权威和客户端纯显示边界。
- [x] `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。
- [ ] 待 Unity 验收：远程敌人和 Boss 子弹飞行连续平滑，命中/超时后仍能正常消失。

## V1远程敌人投射物插值教程补充（2026-08-26）

- [x] `Doc/NetworkCombatLifecycleGuide.html` 新增远程敌人子弹插值的完整执行步骤：服务端固定 Tick、客户端渲染帧、快照目标、插值起点和最终显示。
- [x] 教程解释同一份 ECS 快照会被多个渲染帧重复读取，以及 `TargetServerTick` 如何避免每帧重置 `ElapsedSeconds`。
- [x] 教程解释新快照从当前 `LocalTransform.Position` 开始，避免子弹在快照到达时从旧目标位置回跳。
- [x] 页面完整源码区加入 `Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyProjectileDisplaySystem.cs`，步骤代码按当前真实行号生成。
- [x] 生成器修正 `StringBuilder.ToString()` 插值写法，避免导航、步骤和完整源码内容出现字面量 `.ToString()`。
- [x] 教程重新生成：19 个可切换步骤、21 个完整源码文件。

## V1联机 Wave 服务端权威生命周期（2026-08-26）

- [x] 新增服务端 `Hotfix/Wave/WaveSimulationRunner`，按房间独立维护当前波次、待生成数量、清场等待和胜负状态。
- [x] Enemy 模块只负责敌人生成、移动、攻击和快照；Wave 模块调用生成入口，不再让 Enemy 模块同时决定切波。
- [x] 联机波次参考单机规则：本波生成完成且场上敌人清空后等待 3 秒，再进入下一波；最后一波不循环时标记胜利。
- [x] 房间所有成员同时死亡时标记失败；单个玩家死亡仍由服务端按 3 秒倒计时复活。
- [x] 新增 `G2C_WaveStateMessage` 协议，已运行 Fantasy 导出器生成客户端和服务端代码。
- [x] 新增客户端 `FantasyNetScripts/Wave` 模块：Handler、网络纯值快照和 ECS `NetworkWaveState`。
- [x] Wave HUD 联机时优先读取服务端状态，单机继续读取原有 `EnemyWaveState`，避免单机逻辑被破坏。
- [x] RestartPanel 联机结束时读取服务端胜负状态；暂时禁止直接重载已结束的联机 GameScene，离开房间/重新开始协议后续单独实现。
- [x] `Assembly-CSharp.csproj`、服务端 `Hotfix.csproj` 构建通过，0 警告、0 错误。
- [ ] 待 Unity 双客户端验证：波次编号和剩余敌人数一致、清场 3 秒后共同进入下一波、最后一波胜利、全员死亡失败。

## V1联机 WaveDuration 与波次 HUD 倒计时同步（2026-08-26）

- [x] 服务端 `EnemyWaveRule` 增加 `Duration`，当前与 Unity `EnemyWaveConfig.asset` 的 200 秒、10 秒、40 秒保持一致。
- [x] 每个 `Room` 独立累计 `EnemyWaveElapsedTime`，服务端按固定 Tick 计算本房间当前波次剩余时间。
- [x] `WaveStateBroadcastHelper` 将 `ceil(WaveDuration - ElapsedTime)` 写入已有协议字段 `RemainingSeconds`，没有新增重复协议字段。
- [x] `WaveSimulationRunner` 在持续时间到达或敌人全部清空时标记 `IsWaveEnded`；客户端在等待下一波期间显示“波次结束”。
- [x] 持续时间到达时服务端清理剩余敌人，最后一波按单机规则直接进入胜利，其余波次等待清场间隔后进入下一波。
- [x] 服务端 `Hotfix.csproj` 和 Unity `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。
- [ ] 待 Unity 双客户端验证截图中的“波次剩余时间”和“剩余敌人”在两端一致，并验证倒计时归零后的切波行为。

## V1联机波次 NotifyView 通知同步（2026-08-26）

- [x] 修复联机切换波次时 `NotifyView` 不显示“第 X 波次开始”的问题。
- [x] `NotifyBridge` 新增 `NetworkWaveState` 查询：联机时读取服务端权威波次，不再只监听单机 `EnemyWaveState`。
- [x] 同一房间同一波次只显示一次；切换房间时重置记录，确保新房间第 1 波可以再次显示。
- [x] 协议 `G2C_WaveStateMessage` 新增 `HasBoss` 字段，Boss 波显示“高危Boss出现”，与单机通知保持一致。
- [x] 网络状态无效时继续使用原有单机波次逻辑，单机模式行为不变。
- [x] 已运行 Fantasy 协议导出器；服务端 `Hotfix.csproj` 与 Unity `Assembly-CSharp.csproj` 均构建通过，0 警告、0 错误。
- [ ] 待 Unity 验收：进入第 1 波显示一次、切换第 2 波显示一次、Boss 波显示两行通知、同一波不重复弹出。

## V1联机全员确认重新开始（2026-08-26）

- [x] 修复联机结算时重新开始按钮被错误禁用的问题。
- [x] 新增 `C2G_RestartRoomMessage`：玩家点击按钮后只提交自己的重新开始确认，不直接重载场景。
- [x] 服务端 `Room` 模块按成员记录 `IsRestartReady`，只有房间内所有成员确认后才真正重置对局。
- [x] 全员确认后保留角色和武器配置，重置玩家生命、死亡状态、位置、输入确认缓存、敌人和 Wave 进度。
- [x] 服务端通过 `RoomStateBroadcastHelper` 广播重新开始确认状态；下一份 Wave/玩家快照让所有客户端恢复游戏。
- [x] 客户端 `RestartPanelBridge` 联机时等待服务端重置，收到进行中状态后自动隐藏结算面板；单机仍直接重载 GameScene。
- [x] Fantasy 协议已重新导出；服务端 `Hotfix.csproj` 与 Unity `Assembly-CSharp.csproj` 均构建通过，0 警告、0 错误。
- [ ] 待 Unity 双客户端验收：一人点击后不立即重开，双方都点击后同时回到第 1 波，玩家和武器表现恢复正常。

补充修复（2026-08-26）：重新开始时服务端不再将全局 `ServerTick` 重置为 0，并在全员确认完成后立即广播新的进行中 Wave 状态。此前客户端会把新一局 Tick 视为旧快照而拒绝，导致结算面板一直停留。

再次修复（2026-08-26）：Fantasy `Entity.Dispose()` 会将 Scene 级模拟状态移除并清零，
因此 Enemy/Movement 停止定时器时改为只移除 Timer、保留状态实体和递增 Tick；全员确认后同时重启
Movement 与 Enemy 两个定时器，确保玩家输入、位置快照和敌人 Wave 循环都恢复。

## V1联机 Wave、提示、结算与重新开始教程（2026-08-26）

- [x] 新增 `Doc/GenerateNetworkWaveRestartGuide.ps1`，从当前真实源码生成逐步教程。
- [x] 新增 `Doc/NetworkWaveRestartGuide.html`，覆盖服务端固定 Tick、房间独立 Wave 推进、Wave 快照、ECS Bridge、Wave HUD、NotifyView、RestartPanel 和全员重新开始。
- [x] 页面提供 16 个可切换步骤，每一步显示解释、设计原因、思考题、边界说明和对应真实文件/行号。
- [x] 页面底部提供本流程涉及 13 个客户端、服务端和协议文件的完整源码，不仅是关键代码摘录。
- [x] 生成器运行成功：16 个步骤、13 个完整源码文件；已检查没有字面量 `.ToString()` 占位符和缺失源码。

## V1 Wave 模块代码瘦身（2026-08-26）

- [x] `NotifyBridge` 合并单双机重复的波次提示文本、显示计时和去重写入逻辑。
- [x] `WaveStateBroadcastHelper` 缓存当前波次规则，删除重复的索引边界判断，同时保持剩余秒数和 Boss 判断不变。
- [x] `WaveSimulationRunner.Advance` 缓存下一波规则，删除重复的数组索引读取。
- [x] 保留网络快照、ECS 状态和三个 UI Bridge 的独立职责；没有删除看似相似但生命周期不同的数据结构。
- [x] 重新生成 `NetworkWaveRestartGuide.html`，确保教程代码与瘦身后的真实源码一致。
- [x] 服务端 `Hotfix.csproj` 与 Unity `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。

## V1 联机属性升级与商店：单机流程分析与接入边界

### 当前单机流程

- [x] `EnemyWaveSystem` 在本波清空后等待 `PlayerUpgradeState.PendingSelections`、`PlayerUpgradeChoiceState.IsWaitingForSelection` 和 `PlayerShopState.IsReadyToContinue`，不会在结算未完成时切入下一波。
- [x] `PlayerUpgradeOptionGenerationSystem` 从 `UpgradeCardPoolEntry` 抽取属性卡，写入 `UpgradeCardOption` Buffer；`UpgradeAttrPanelBridge` 只把 UI 的选择索引写回 `PlayerUpgradeChoiceState`。
- [x] `PlayerUpgradeSelectionSystem` 读取选择结果并调用 `CardEffect.ApplyEffect`，修改移动速度、拾取范围、拾取速度、最大生命和武器运行时组件。
- [x] `PlayerShopSystem` 生成商店卡；购买、刷新、锁定、继续操作只写入 `PlayerShopCommand`，金币、槽位、扣款、效果和波次放行由 ECS 系统校验并执行。
- [x] 单机卡牌随机、金币和属性最终值都只存在当前客户端 ECS；这也是单机能直接运行、联机不能直接照搬的原因。

### 联机必须迁移到服务端的权威状态

- [ ] `RoomPlayer` 保存局内金币、最大/当前生命、移动速度、拾取属性、武器运行时等级/伤害等状态。
- [ ] `Room` 保存结算阶段、当前波次，以及每个成员是否完成属性选择、商店和继续确认。
- [ ] 服务端生成本轮可选卡牌的稳定 `CardId`；客户端只提交 `CardId`，不提交索引、价格、伤害或最终属性值。
- [ ] 服务端根据自己的卡牌目录校验价格、拥有条件、槽位和效果，再广播结果；客户端只把结果映射回本地 ECS/UI。

### 接入顺序

1. 服务端生成属性卡 -> 客户端显示 -> 客户端提交 `CardId` -> 服务端应用 -> 广播运行时属性。
2. 双客户端验证属性结果一致后，再接入商店购买、刷新、锁定。
3. 最后接入全员完成商店后的服务端放行，并让联机客户端停止用本地 `EnemyWaveSystem` 决定切波。

当前阶段只完成单机分析和边界定义，尚未修改属性/商店协议或服务端玩法逻辑。

## V1 联机属性升级第一阶段

- [x] 在 `OuterMessage.proto` 新增服务端属性结算快照、属性卡纯值和属性选择 RPC。
- [x] 新增服务端 `Hotfix/Upgrade` 模块：卡牌目录、结算阶段、CardId 校验、效果应用和状态广播。
- [x] 服务端非最后一波清场后暂停 Wave，等待房间所有成员完成属性选择。
- [x] 客户端新增 `FantasyNetScripts/Upgrade` 模块，复制属性快照并驱动现有属性面板。
- [x] 客户端提交稳定 `CardId`，不提交属性最终值；服务端响应的 HP、移速和拾取属性写回本地 ECS。
- [x] 联机时停用本地属性抽卡/选择系统，避免客户端自行生成另一套卡牌结果。
- [x] 服务端 `Hotfix.csproj` 与 Unity `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。
- [x] 敌人击杀时服务端按敌人类型增加 `RoomPlayer.Gold`，商店购买不再只能使用 0 金币。
- [ ] 待双客户端验收：非最后一波清场后两端显示属性牌；两端分别选择后服务端日志显示完成；移速、拾取和最大生命效果生效。

当时边界（已由后续章节推进）：商店购买、刷新、锁定和全员继续尚未接入联机协议；单机商店逻辑保持不变。

## V1 联机商店第一阶段

- [x] 新增商店状态、商店卡和购买/继续协议，并通过 Fantasy 导出器生成两端代码。
- [x] 新增服务端 `ShopCardCatalog`、`ShopSettlementHelper` 和 `ShopStateBroadcastHelper`。
- [x] 属性选择和商店改为按玩家独立推进；玩家完成自己的属性选择后立即打开自己的商店。
- [x] 客户端复用现有 `UpgradeShopPanel` 显示服务端卡牌和金币。
- [x] 购买请求只提交稳定 `CardId`；服务端校验卡牌、金币并应用属性效果。
- [x] 客户端把购买后的服务端金币和运行属性写回 ECS。
- [x] `C2G_ContinueShopMessage` 只记录当前成员确认；只有所有成员都完成属性和商店后才恢复 Wave。
- [x] 服务端 `Hotfix.csproj` 与 Unity `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。
- [ ] 待双客户端验收：属性选择完成后商店显示；购买属性卡后效果生效；一方继续时另一方仍停留；全员继续后进入下一波。

当时边界（刷新已由后续章节接入）：商店刷新、锁定、已购买卡牌列表和武器卡购买表现尚未联机化；单机商店完整逻辑保持不变。

## V1 联机结算按玩家独立推进（2026-08-26）

- [x] `RoomPlayer.PendingUpgradeSelections` 保存每名玩家自己的待选属性次数；为 0 的玩家跳过属性面板。
- [x] `RoomPlayer.IsShopOpen` 与 `IsShopReady` 分离，服务端可以区分“尚未进入商店”和“已进入但未点击继续”。
- [x] `UpgradeSettlementHelper` 不再等待全员属性完成；每名玩家选择完成后立即触发自己的商店打开。
- [x] `ShopSettlementHelper` 只给已完成属性的成员打开商店，允许房间成员同时处于属性和商店两个不同阶段。
- [x] Wave 只等待所有成员完成自己的商店，不再要求所有成员同时完成属性选择。
- [x] 当前没有经验/掉落系统，因此每波暂时把每名玩家的待选次数初始化为 1；后续由经验结算写入真实次数即可。
- [x] 服务端 `Hotfix.csproj` 与 Unity `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。
- [ ] 待双客户端验收：一名玩家先选属性后立即看到商店；另一名玩家仍可停留在属性面板；两人分别点击商店继续后进入下一波。

## V1 联机商店确认后的面板状态（2026-08-27）

- [x] `G2C_ShopStateMessage.IsReady` 标识当前客户端对应成员是否已经点击商店继续。
- [x] 已确认玩家的商店面板保持显示，但购买、刷新、锁定和继续按钮全部不可交互。
- [x] 只有所有成员都确认后，服务端才广播 `IsOpen=false`，客户端统一关闭商店并继续 Wave。
- [x] 联机锁定仍未接入服务端协议；确认后的状态不会再误写入本地 ECS。属性/商店刷新已在后续章节接入。
- [x] Fantasy 协议已重新导出；服务端构建 0 警告、0 错误，Unity 构建 0 错误（保留项目原有 1 条 UniTask 分析器警告）。

## V1 提前清场后的结算延迟（2026-08-27）

- [x] 提前击杀完本波全部敌人后，服务端先标记本波结束并等待 2 秒，再开启属性/商店结算。
- [x] 新增 `Room.WaveSettlementDelayTimer`，与商店完成后的 `EnemyWaveClearTimer` 分开计时。
- [x] 波次持续时间自然结束时跳过这段提前清场等待；最后一波胜利逻辑保持不变。
- [x] `EnemyConstants.WaveClearDelay` 原有 3 秒切波等待保持不变。
- [x] 服务端 `Hotfix.csproj` 构建通过，0 警告、0 错误。

## V1 局内金币改为初始值与掉落物来源（2026-08-27）

- [x] 移除服务端击杀敌人后直接增加金币的逻辑。
- [x] 玩家正式进入一局时由服务端初始化 `RoomPlayer.InitialMatchGold = 50`。
- [x] 玩家重新开始对局时再次重置为 50，上一局金币不会保留。
- [x] 联机金币掉落物已接入：玩家通过服务端校验的拾取请求后才增加金币。

- [x] 玩家位置快照携带服务端金币，进入对局后的 50 金币会同步到客户端 ECS 和 HUD。

## V1 商店卡池类型修正（2026-08-27）

- [x] 属性升级阶段继续使用属性卡（`Attribute`）。
- [x] 商店阶段只展示 `Item` 和 `Weapon` 类型卡牌，不再混入属性卡。
- [x] 当前 Item 卡可以正常购买并应用服务端效果。
- [x] Weapon 卡已进入商店展示；武器栏位、等级和运行时数值已由后续“商店武器首次获得与重复升级”章节接入服务端权威流程。
- [x] 服务端在生成商店成员列表、广播商店快照和处理购买请求时都执行类型校验，属性卡即使误配置进目录也不会进入商店。

## V1 属性面板与商店刷新（2026-08-27）

- [x] `OuterMessage.proto` 增加属性刷新和商店刷新请求/响应，并已通过 Fantasy 协议导出器重新生成客户端与服务端代码。
- [x] 服务端按玩家保存刷新费用和刷新次数；首次刷新消耗 1 金币，之后费用翻倍，金币不足或阶段不允许刷新时拒绝请求且不扣款。
- [x] 服务端负责抽取新卡、更新玩家当前卡牌列表，并广播新的权威状态；客户端不自行决定费用、卡牌或扣款结果。
- [x] 属性面板和商店面板 Bridge 已接入刷新 RPC，成功后立即更新金币、费用、刷新次数和卡牌显示，失败只打印错误并保留原状态。
- [x] 属性刷新状态签名包含卡牌 ID、金币、费用和刷新次数，卡牌数量不变但顺序变化时也会重新绘制。
- [x] 单机刷新逻辑保持不变，联机分支只发送刷新意图；两套逻辑不会互相写入。
- [x] `Hotfix.csproj`、`Main.csproj` 和 `Assembly-CSharp.csproj` 构建通过，0 警告、0 错误。

待双客户端验收：属性面板刷新扣款和换牌、商店刷新扣款和换牌、金币不足拒绝、点击继续后不能刷新。

## V1 波次切换时按最终最大生命回满（2026-08-27）

- [x] 服务端在 `WaveSimulationRunner.Advance` 真正进入下一波时，将每名玩家的 `CurrentHp` 设置为结算后的 `MaxHp`。
- [x] 属性卡和商店道具对最大生命的加成先完成，再执行回满血，因此恢复值包含本轮全部生命加成。
- [x] 生命状态继续通过现有玩家位置/生命快照同步到客户端 ECS 和 HUD，客户端不自行决定恢复值。
- [x] 单机原有的波次切换回血逻辑保持不变。

待联机验收：第一波受伤后完成属性/商店结算进入第二波，确认两端血条都恢复到加成后的最大生命。

## V1 商店全员确认后立即进入下一波（2026-08-27）

- [x] `EnemyConstants.WaveClearDelay` 已暂时设为 `0`。
- [x] 房间内所有玩家完成商店后，不再额外等待 3 秒，服务端下一次固定 Tick 直接进入下一波。
- [x] 提前清场后进入属性/商店前的 2 秒展示延迟保持不变。
- [x] 后续如需增加等待时间，只需重新配置 `WaveClearDelay`，不需要修改波次流程代码。

## V1 商店武器首次获得与重复升级（2026-08-27）

- [x] 服务端 `RoomPlayer.Weapons` 保存本局每名玩家的完整武器运行时状态；首次购买创建 `Level=1`，重复购买同一 `WeaponId` 只升级原状态，不新增栏位。
- [x] 服务端继续限制最多 6 把不同武器，并在扣金币前校验卡牌归属、商店阶段和余额；任意拒绝都不会扣款。
- [x] `C2G_PurchaseShopCardRequest` 成功响应返回购买后的完整武器列表，客户端据此更新本地 ECS 武器数值。
- [x] 购买成功后额外广播 `G2C_RoomStateMessage`，其他客户端可以立即获得该玩家新武器或升级后的运行时状态。
- [x] 远端武器表现按 `RoomPlayerId + WeaponId` 管理，一名玩家可以同时显示多把环绕/领域武器；直线武器仍只在服务端开火事件到达时生成飞行子弹。
- [x] 远端武器显示实体使用服务端的环绕数量、旋转速度和领域范围；远端只负责表现，不参与本地伤害计算。
- [x] 本地领域武器重复升级时保留已有 `AreaBulletWeaponReference` 和冷却状态，避免升级产生重复领域或让旧领域失去引用。
- [x] 服务端 `Hotfix.csproj` 与 Unity `Assembly-CSharp.csproj` 构建通过，均为 0 警告、0 错误。
- [ ] `Main.csproj` 待停止当前正在运行的 `Main.exe` 后重新构建；本次未结束用户进程，也未启动服务端。
- [ ] 待双客户端验收：首次购买新武器、重复购买同武器升级、武器栏位上限、另一客户端看到多把远端武器。

### 武器卡购买按钮修正

- [x] 修复客户端 `UpgradeShopPanelBridge` 中遗留的 `!isWeapon` 限制；服务端已经支持武器卡首次购买和重复升级，客户端不再把武器卡按钮强制设为灰色。
- [x] 客户端现在只根据商店是否打开、玩家是否已点击继续和当前金币显示购买按钮；武器栏位、卡牌归属、价格和重复购买规则仍由服务端最终校验。
- [x] 联机商店武器描述已接入单机同一套规则：首次获得显示 `WeaponBaseDescription` 和基础数值；已有武器显示 `WeaponUpgradeDescription`，并替换升级前后的实际数值。
## V1 波次结算到下一波完整流程文档（2026-08-27）

- [x] 已整理波次结束、提前清场延迟、属性结算、商店结算、卡牌应用、全员继续、回血和下一波生成的完整执行链。
- [x] 已覆盖 Item 道具卡修改玩家属性、Weapon 武器卡首次获得与重复升级，以及客户端 ECS 应用入口。
- [x] 已标注服务端文件、客户端 Handler、Network Snapshot、UI Bridge 和 ECS Applier 的真实代码位置。
- [x] 已生成可逐步跳转的交互式文档：`network-wave-settlement-guide.html`（线程可视化目录）。

## V1 波次、属性和商店结算代码瘦身（2026-08-27）

- [x] `RoomPlayer.ResetSettlementState()` 统一处理属性/商店结算字段的重置。
- [x] 新建成员、进入选择、重新开始、进入对局和切换下一波不再重复手写同一组清理逻辑。
- [x] 保留 Wave、Upgrade、Shop、网络快照、UI Bridge 和 ECS Applier 的职责边界，功能和协议不变。
- [x] 服务端 Hotfix 构建通过，0 警告、0 错误。

## V1 联机掉落物显示与拾取修复（2026-08-27）

- [x] 服务端掉落保存地面权威坐标，视觉高度由客户端表现层处理。
- [x] 新增掉落预制体注册表，经验球和金币不再依赖死亡敌人实体查找。
- [x] 客户端创建经验球/金币 ECS 显示实体，并抬高到可见位置。
- [x] 接入单机式吸附半径、吸附速度和拾取半径，拾取只发送意图。
- [x] 客户端和服务端统一按水平距离检测，客户端支持拾取请求重试。
- [x] 拾取成功后服务端才增加金币/经验，玩家快照继续同步 HUD 数据。
- [x] `Hotfix.csproj`、`Assembly-CSharp.csproj` 构建通过，0 错误、0 警告。
- [ ] 待 Unity 重新烘焙 `EntityScene` 并双客户端验收掉落显示、吸附、拾取和经验升级分支。

## V1 联机掉落拾取跨客户端表现同步（2026-08-27）

- [x] 新增 `G2C_LootPickedMessage`：服务端确认拾取后立即广播 `DropId` 和拾取者 `RoomPlayerId`。
- [x] 客户端通过 Network Manager 和 ECS Bridge 保存拾取事件，不直接从事件修改金币或经验。
- [x] 掉落物会飞向对应的本地或远端玩家，动画结束后销毁；完整掉落快照仍负责最终一致清理。
- [x] A 客户端可以看到 B 拾取掉落物的表现，B 客户端也使用同一事件播放本地表现。
- [x] 切换房间或断线时清理未消费的拾取事件，避免旧房间事件污染新房间。
- [x] `Hotfix.csproj`、`Assembly-CSharp.csproj` 构建通过，0 错误、0 警告。
- [ ] 待 Unity 双客户端验收：B 靠近掉落物后，A/B 两端掉落物都飞向 B 并消失，服务端打印一次 `[Loot] Picked`，两端金币/经验随后同步。

## V1 联机掉落拾取时序与 ECS 句柄修复（2026-08-27）

- [x] 修复 `NetworkLootDisplaySystem` 在 `EntityCommandBuffer.Playback` 后继续访问 `NetworkLootDrop` Buffer 导致的 `ObjectDisposedException`。
- [x] 掉落物从完整快照消失后增加 1 秒保护窗口，等待可能迟到的 `G2C_LootPickedMessage`，避免 A 端提前销毁后无法播放 B 的拾取表现。
- [x] 拾取事件到达后，掉落物飞向对应 `RoomPlayerId` 的本地或远端玩家，并在动画完成后销毁。
- [x] 增加“等待事件 / 开始动画 / 动画完成”日志，便于区分网络事件、玩家实体生成和表现阶段问题。
- [x] `Hotfix.csproj`、`Assembly-CSharp.csproj` 构建通过，`Assembly-CSharp.csproj` 0 错误、0 警告。

## V1 联机掉落 ECS Buffer 句柄稳定性（2026-08-27）

- [x] 修复显示系统在修改拾取事件 Buffer 时继续读取掉落 Buffer 导致的 `ObjectDisposedException`。
- [x] 掉落快照和拾取事件先复制到临时 NativeList，后续不再跨结构变化读取原 DynamicBuffer。
- [ ] 待 Unity 双客户端再次验证本地拾取无异常，且远端客户端同步播放拾取表现。

## V1 联机掉落物吸附范围统一（2026-08-27）

- [x] 服务端玩家位置快照同步 `PickupRange`、`PickupSpeed`。
- [x] 本地和远端玩家实体按各自 `RoomPlayerId` 应用服务端吸附属性。
- [x] 网络掉落物吸附目标支持本地与远端玩家，并在吸附开始后锁定目标。
- [x] 拾取请求仍只由本地玩家发送，服务端继续执行唯一的合法性和奖励结算。
- [x] 联机本地和远端的开始吸附范围统一使用服务端 `PickupRange`；最终拾取半径和奖励校验保持原有规则。
- [x] 服务端在掉落快照中广播统一的 `AttractedRoomPlayerId`，消除本地预测与远端插值造成的吸附触发差异。
- [ ] 待 Unity 双客户端验证：B 在本地吸附范围内拾取时，A 端远端 B 使用相同范围吸附并通过拾取事件消失。

## V1 服务端完整波次配置（2026-08-27）

- [x] `EnemyWaveRule` 覆盖普通敌人权重、普通敌人数量、Boss 类型/数量、生成间隔、清场等待、持续时间、生成距离和场上敌人上限。
- [x] 普通敌人与 Boss 使用独立生成计数；`RemainingEnemies` 同时包含未生成敌人和场上敌人。
- [x] 服务端按权重决定普通敌人类型，客户端仅按快照类型创建表现预制体。
- [x] 每波使用独立 `WaveClearDelay`，保持提前清场的 2 秒结算展示延迟。
- [x] `Hotfix.csproj` 构建通过，0 个警告、0 个错误。
- [ ] 待双客户端验证混合普通敌人权重、Boss 数量、场上上限和每波清场等待。

## V1 联机 Boss UI（2026-08-27）

- [x] Boss 波次使用服务端 `HasBoss` 快照触发“高危Boss出现”通知，普通波次不会显示 Boss 文案。
- [x] `BossStatusBridge` 支持读取联机远端 Boss 的 `NetworkEnemyHealth`，并显示 Boss 名称和血条。
- [x] 单机 BossStatusView 逻辑保持兼容。
- [x] Boss 被服务端移除或死亡后自动隐藏血条。
- [x] `Assembly-CSharp.csproj` 构建通过，0 个警告、0 个错误。
- [ ] 待双客户端验收 Boss 波次通知、Boss 血条扣血和死亡隐藏。

## V1 波次结算与重开修复（2026-08-28）

- [x] 进入下一波前清空上一波遗留的服务端掉落物。
- [x] 全员重开时恢复玩家默认移速、拾取范围和拾取速度，避免局内属性跨局残留。
- [x] 商店购买后由服务端补充一张未展示卡，并广播最新商店快照。
- [x] 属性选择成功后继续选择时生成下一组选项；完成选择后立即进入个人商店。
- [ ] 联机商店锁定：当前未接入协议和服务端状态，仍是待开发项。
- [ ] 待构建与双客户端验收上述修复。

## V1 联机商店锁定（2026-08-28）

- [x] 新增锁定/解锁请求和响应协议，并完成 Fantasy 协议导出。
- [x] 服务端按 `RoomPlayer` 保存每名玩家独立的锁定卡列表。
- [x] 刷新商店时保留锁定卡，只替换未锁定卡并补足空位。
- [x] 购买卡牌后移除对应锁定状态并补充新卡。
- [x] 商店快照和刷新响应同步每张卡的 `IsLocked`，客户端 UI 显示权威锁定状态。
- [x] 客户端 `UpgradeShopPanelBridge` 已发送联机锁定意图，并阻止重复请求。
- [ ] 待双客户端验收：锁定卡刷新后保留、解锁卡刷新后替换、购买锁定卡后免费重抽、另一端不会看到不属于自己的锁定状态。

## V1 属性选择与商店购买后的免费刷新（2026-08-28）

- [x] 属性卡选择后仍有待选次数时，服务端立即生成下一组选项，不消耗刷新金币。
- [x] 商店购买后自动完整重抽未锁定卡，锁定卡保持不变。
- [x] 自动重抽不扣金币、不增加手动刷新次数、不改变下一次手动刷新的费用。
- [x] 自动重抽结果由服务端生成并广播，客户端只显示快照。
- [ ] 待双客户端验收：多次属性选择自动换牌；购买 Item/Weapon 后未锁定卡全部变化；锁定卡和金币保持正确。

## V1 商店刷新与掉落模块优化（2026-08-28）

- [x] 统一服务端商店卡列表重建和可操作成员校验，减少重复分支。
- [x] 保持手动刷新收费、购买后免费重抽和锁定卡保留的原有行为。
- [x] 掉落吸附目标每枚快照只计算一次，减少多房间成员下的重复计算。
- [x] 客户端掉落预制体查找和显示实体索引复用，减少每枚掉落的重复 ECS 查询。
- [x] 合并掉落显示/拾取动画中的公共玩家查找和关联实体销毁代码。
- [x] 合并商店 Bridge 的重复刷新入口和金币同步代码。
- [x] `Hotfix.csproj`、`Assembly-CSharp.csproj` 构建通过，0 错误、0 警告。
- [ ] 待双客户端回归：手动刷新收费、购买免费重抽、锁定牌保留、掉落吸附/拾取/跨客户端表现。
## V1 大厅与房间 UI 重构（2026-08-28）

- [x] 大厅创建、按 ID 加入和服务端房间列表展示。
- [x] 创建房间弹窗、列表房间项和错误提示面板。
- [x] 房间面板显示房间 ID、人数/准备人数，区分房主开始和成员准备。
- [x] 主动离开房间并复用服务端断线清理、房主移交和空房销毁逻辑。
- [x] 房主开始规则改为只检查非房主成员准备状态。
- [ ] 待 Unity 重新构建 YooAsset 模拟包并双客户端验收创建、列表加入、满房提示、准备/开始和离开流程。

## V1 游戏内设置与离房（2026-08-28）

- [x] `SettingPanel` 接入 UIManager，并动态挂载到持久化 GlobalCanvas。
- [x] GameScene 的 `BtnSetting` 点击打开设置面板，关闭按钮可隐藏面板。
- [x] 返回主界面清理本地/远端运行时玩家 ECS 实体及武器，发送已有离房请求。
- [x] 离房成功、失败或连接已断开时均清理客户端房间身份并返回 MainScene。
- [ ] 待 Unity 重新构建 YooAsset 模拟包并验证双客户端离房时远端玩家消失。
- [x] 返回主界面清理玩家前等待当前帧 ECS ECB 播放，避免 `The entity does not exist`。
- [x] 退出期间暂停消融子实体初始化 ECB，避免延迟添加组件操作已销毁实体；回到 MainScene 后恢复玩家生成。
- [x] 设置面板缓存复用时恢复返回按钮可交互状态，支持多次进入/退出游戏。

## YooAsset 编辑器模拟构建（2026-08-28）

- [x] 删除模拟构建缓存复用；每次 PlayMode 都重新生成资源包清单。
- [ ] 待 Unity 验证 `SettingPanel` 能以 `UIPrefab/SettingPanel` 正常加载。

## 创建房间人数配置（2026-08-29）

- [x] 创建面板读取最大人数输入，默认 2 人，客户端校验 1～8 人。
- [x] 服务端校验人数范围并保存每个房间独立的最大人数。
- [x] 房间列表、加入满房判断和房间状态广播使用服务端确认的人数。
- [ ] 待 Unity 多客户端验收 3～8 人房间的加入、准备、角色选择和开始流程。
