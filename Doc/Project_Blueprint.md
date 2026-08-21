# ECS SurvivorsLike 项目蓝图

## 1. 项目目标

制作一个俯视角 3D SurvivorsLike PvE 合作游戏，重点展示：

- Unity Entities/DOTS、Job、Burst 和大量实体性能
- 服务端权威的多人状态同步
- 本地玩家移动预测与状态校正
- Fantasy 网络框架的协议、Session、房间和服务器 Entity/Scene
- 可扩展的 ECS 战斗架构

第一版目标为：单机完整玩法 + 本地 Fantasy Server + 最多两人房间联机 + 基础账号/角色持久化入口。

## UI 资源与场景边界

- `MainScene` 是 UI 框架入口场景，放置唯一的 `UIManager` 和 `AssetLauncher`。
- `UIManager` 使用 `DontDestroyOnLoad` 跨场景持久化，负责 Overlay 面板的创建、缓存、隐藏和释放。
- 低频面板通过 YooAsset `UIPrefab` 包按需异步加载；面板预制体不需要预先存在于场景中。
- 当前已接入 `UpgradeAttrPanel`、`UpgradeShopPanel`、`DeathPanel` 和 `PausePanel`，资源地址使用 `UIPrefab/<Address>`。
- 主界面开始按钮通过 `YooAssetManager.LoadSceneAsync("Scene", "GameScene")` 进入游戏，禁止直接绕过资源管理器调用场景 API。
- `GameHudView` 属于 GameScene 的场景级 UI，由 GameScene 内的 Bridge 绑定 ECS 数据；UIManager 不长期保存 GameHud 引用。
- 场景切换时 UIManager 关闭低频 Overlay，避免从游戏返回主界面后残留升级、商店或暂停状态。
- 当前商店卡牌和栏位预制体仍是 UIManager 的临时 Inspector 引用，后续统一迁移到 YooAsset。
- YooAsset 的 `PackageUpdateConfig.json` 是资源包启用清单：只初始化和更新其中列出的包；暂未使用的 `Prefab`、`Code` 等包可以不创建或不加入配置。
- 只有清单包含 `Code` 时才执行 HybridCLR DLL/AOT 元数据加载，代码热更新阶段再启用该包。

## 2. 版本边界

### V0：单机垂直切片

- 一张固定地图
- 玩家移动、旋转、冲刺
- 自动直线子弹
- 环绕伤害
- 玩家范围伤害
- 普通近战敌人、远程敌人、小 Boss
- 固定波次和 5-10 分钟对局
- 经验、升级、卡牌三选一或多选一
- 卡牌类型包含属性卡、武器卡和道具卡；道具卡使用独立描述字段，具体效果按后续设计接入
- 生命、护盾、攻击、攻击范围、攻击速度、暴击、拾取范围
- 暴击、击退、减速
- Boss、死亡、复活和结算

### V1：双人房间联机

- Fantasy Server 单进程本地运行，使用一个 Room Scene 管理房间
- 临时玩家 ID、客户端连接状态、房间列表和房间详情
- 创建房间、加入房间、离开房间、房主、准备、开始、结束
- 房间最多两人；预留最大人数配置字段，未来扩展到四人
- 共享地图、敌人、掉落、经验和波次
- 服务端权威生成、伤害、生命、经验、升级、死亡和结算
- 客户端发送输入与意图：移动、朝向、冲刺、卡牌选择和拾取请求
- 服务端 30 Hz 固定 Tick 模拟，20-30 Hz 快照发送
- 客户端本地预测移动、旋转和冲刺；服务端确认后校正并重放未确认输入
- 远端玩家、敌人和非关键对象使用快照插值
- 房间密码和房主转移接口预留；匹配和断线重连暂不阻塞 V1
- 基础网络调试面板：连接状态、RTT、客户端输入 Tick、服务器 Tick、快照大小、预测误差和实体数量

#### V1 验收条件

1. 两个 Unity 客户端可以连接同一个本机 Fantasy Server。
2. 两个玩家可以通过大厅创建或加入同一房间，准备后由房主开始。
3. 两端都能看到相同的共享敌人、波次和掉落。
4. 服务器决定伤害、死亡、经验、升级和对局结果，客户端不能伪造结果。
5. 本地玩家移动在正常家庭网络延迟下保持即时响应，远端玩家和敌人没有明显跳动。
6. 客户端退出时服务器正确清理房间玩家和战斗实体。
7. 网络调试面板能够展示关键同步指标。

### V2：持久化与同步增强

- MongoDB 账号、角色、解锁内容和局外成长持久化
- 登录、注册或游客账号升级流程；密码不得以明文存储
- 角色选择、初始武器/属性、局外奖励和结算写入
- 房间密码、踢出玩家、房主转移和房间状态恢复
- 断线重连：保留玩家身份和房间席位，在限定时间内重新下发完整权威快照
- 客户端输入序列号、服务端最后确认输入 Tick、输入历史裁剪和预测重放
- 本地子弹/技能预览与服务器权威生成结果对齐
- 命中校正：客户端显示预判命中，服务器最终确认伤害
- 局部回滚：只对本地玩家可预测状态和需要延迟补偿的命中查询进行重模拟
- 网络模拟工具：可配置延迟、抖动、丢包和重复包，验证校正稳定性
- 同步一致性测试：记录输入和快照，检测客户端与服务端的状态误差
- 性能和带宽优化：兴趣范围、快照差分、量化坐标、对象/实体池和批量消息

#### V2 验收条件

1. 玩家账号、角色、解锁内容和局外成长能正确保存并在重启后恢复。
2. 玩家在重连窗口内返回原房间，并能恢复到服务器权威战斗状态。
3. 在 100-200 ms 延迟、轻度抖动条件下，本地移动预测可收敛且没有持续漂移。
4. 子弹、拾取和升级的客户端表现与服务器结果最终一致。
5. 网络模拟、状态误差统计和关键同步测试可重复运行。
6. 快照频率、大小和带宽处于调试面板可观测和可调优的状态。

### V3：完整作品版

- 最大四人合作房间，匹配模式默认四人；保留自定义房间人数配置
- 自动匹配、取消匹配、匹配超时和回退到房间浏览
- 完整断线策略：重连、暂时托管、房主转移、结算保护和异常清理
- 更多可选角色、武器、进化、技能、敌人、Boss 和局外成长内容
- 随机地图或地图模块组合、障碍物布局、出生点规则和寻路优化
- 完整 A* 或导航网格方案，并针对大量敌人进行分层更新和性能预算
- 更严格的固定 Tick 纯 C# 战斗模拟层；按实际收益扩展子弹、命中和服务端历史状态回滚
- 完整视觉与音频表现：动画、特效、受击反馈、死亡表现、战斗音乐和可读性 UI
- 数据质量：存档迁移、配置版本、异常恢复、日志和基础反作弊校验
- 自动化测试、压力测试、双客户端演示、网络录制和可选对局回放
- 部署文档：本机演示、Docker/Linux 部署路径和服务端配置说明
- 求职展示材料：架构图、性能报告、网络调试视频、版本演进记录和操作说明

#### V3 验收条件

1. 新用户可以登录、匹配或创建房间，完成一局最多四人的合作对局。
2. 网络异常、房主离开和重连流程有定义明确、可验证的结果。
3. 在目标性能设备上维持设定的同屏实体数和帧率，并有可复现报告。
4. 文档足以让面试官或其他开发者运行客户端/服务端并理解架构。
5. 项目包含可展示的完整循环、网络能力、性能数据和关键技术取舍说明。

### 暂不作为核心里程碑

- 自动匹配
- 多进程 Gate/Map/Battle
- 复杂随机地图
- 完整回放系统
- PvP
- 严格跨端物理完全确定性

## 2.1 阶段切换规则

- 只有当前版本的验收条件可稳定复现，才进入下一版本。
- 可以提前为后续版本建立接口、组件和文档，但不能让未来功能阻塞当前版本。
- 每次阶段切换前，更新 `Development_Status.md`、`Development_Log.md` 和本蓝图的实际状态。
- 新版本开始时先做一个最小可运行切片，再逐步扩展，禁止一次性接入全部功能。

## 3. 总体架构

```text
Unity Client
├─ Presentation Layer
│  ├─ UI / Camera / Audio / VFX
│  └─ FantasyRuntime connection adapter
├─ Network Adapter
│  ├─ Session
│  ├─ input send queue
│  ├─ snapshot receive queue
│  └─ connection state
├─ Prediction Layer
│  ├─ local input history
│  ├─ predicted player state
│  ├─ server acknowledgement
│  └─ correction / replay
└─ Unity ECS Gameplay
   ├─ player
   ├─ enemy
   ├─ bullet
   ├─ weapon
   ├─ damage
   ├─ wave
   └─ pickup

Fantasy Server
├─ Startup / Fantasy.config
├─ Room Scene
├─ Player Entity
├─ Enemy Entity
├─ Wave / Battle Systems
├─ Authoritative fixed-tick simulation
├─ Protocol handlers
└─ MongoDB adapter (V2)
```

## 4. 权威边界

服务端必须决定：

- 玩家最终位置、旋转和生命状态
- 敌人生成、目标、位置和生命
- 子弹是否生成以及命中结果
- 伤害、暴击、击退、减速和死亡
- 经验、掉落、拾取和升级结果
- 波次开始、结束和 Boss 状态
- 房间状态和玩家加入/离开

客户端可以立即表现但不能最终决定：

- 本地移动预测
- 冲刺表现
- 子弹和特效预览
- UI 动画
- 伤害飘字

## 5. 同步模型

### 输入

客户端按固定输入 Tick 发送：

```text
InputTick
MoveX / MoveY
AimX / AimY
DashPressed
AttackIntent
```

### 快照

服务端定期发送：

```text
ServerTick
LastProcessedInputTick
PlayerState
RemotePlayers
VisibleEnemies
Bullets / Effects when needed
WaveState
```

### 本地玩家

客户端立即执行本地输入，保存输入历史。收到服务端确认后：

1. 把本地状态恢复到服务端权威状态。
2. 删除已经确认的输入。
3. 重放尚未确认的输入。
4. 使用误差阈值决定平滑修正或瞬间修正。

### 远端对象

远端玩家、敌人和非关键对象使用快照插值，不做本地预测。

## 6. Tick 与物理策略

- 服务端目标模拟 Tick：30 Hz
- 快照发送：20-30 Hz
- Unity 渲染：独立于网络 Tick
- 网络状态使用整数 Tick，不使用渲染帧作为同步依据
- 第一版不追求 Unity Physics 与服务端物理完全一致
- 联机关键结果逐步迁移到固定 Tick 的可预测数学逻辑
- Unity Physics 可继续用于本地表现、障碍物和开发阶段碰撞验证

## 7. ECS 模块拆分

当前项目建议拆分为：

- `Gameplay/Player`：输入、移动、旋转、生命、复活
- `Gameplay/Enemy`：生成、追踪、远程攻击、死亡
- `Gameplay/Weapon`：武器配置、冷却、索敌、发射
- `Gameplay/Bullet`：子弹移动、生命周期、命中表现
- `Gameplay/Damage`：伤害事件、修正、护甲、生命、死亡
- `Gameplay/Wave`：波次、出生点、强度和 Boss
- `Gameplay/Experience`：经验、升级、卡牌选择
- `Gameplay/Pickup`：掉落、吸附、拾取和同步
- `Networking`：连接、消息、输入队列、快照队列
- `Prediction`：输入历史、预测状态、校正和重放
- `Debug`：Tick、RTT、带宽、实体数量、预测误差

### 波次结束规则

- 每个波次独立配置 `WaveDuration`，`0` 表示不限制持续时间。
- 波次在“持续时间到达”或“本波计划的所有敌人都已生成且场上敌人全部被玩家击杀”任一条件满足时结束；仍有敌人未生成时，即使场上暂时没有敌人，也不能提前结束。
- 持续时间到达时，场上仍存活的敌人直接销毁，不启用 `CharacterDead`，不生成经验球。
- 玩家正常造成的死亡仍走原有死亡、消融、销毁和经验掉落流程。
- 波次结束后继续使用 `WaveClearDelay` 作为进入下一波前的等待时间。
- 波次进行中获得的升级只累计待选择次数，不立即展示卡牌；波次结束后逐轮展示并处理卡牌选择，全部选择完成后才继续 `WaveClearDelay` 和下一波流程。
- 每个波次可配置多个普通敌人预制体，每个候选项使用整数 `Weight` 配置权重；每次普通敌人生成独立进行一次加权随机抽样。
- 波次不再使用单一敌人预制体字段；普通敌人全部通过 `EnemyOptions` 配置。每波可额外配置 `BossPrefab` 和 `BossCount`，普通敌人生成完后再生成指定数量的 Boss。
- 波次结束判断和剩余敌人 HUD 同时统计未生成普通敌人、未生成 Boss 以及场上存活敌人。

### 远程敌人规则

- `YuanChengEnemy` 使用独立的攻击范围 `a` 和停止距离 `b` 配置；烘焙时保证 `0 <= b <= a`，避免敌人在攻击范围外停止导致无法攻击。
- 远程敌人距离玩家大于 `b` 时持续靠近，距离小于 `b` 时向外移动，正常情况下保持与玩家约 `b` 的最小距离。
- 当玩家距离小于攻击范围 `a` 时，远程敌人按攻击冷却生成 `YuanChengEnemyBullet`，子弹命中玩家后写入统一 `DamageThisFrame` 伤害缓冲。
- 远程子弹使用 `EnemyBullet` 物理层，进入移动更新后沿生成方向飞行，命中或生命周期结束后销毁；移动系统读取销毁状态前必须等待物理攻击 Job 完成，玩家死亡或处于复活无敌期间时不造成伤害。

### 第一种 Boss 规则

- `BossOneEnemy` 使用独立的 `BossOneAuthoring`，不同时挂载 `EnemyAuthoring` 或 `YuanChengEnemyAuthoring`，避免重复添加 `EnemyTag` 和多个系统同时写入移动、攻击状态。
- Boss 近战部分复用 `CharacterAuthoring`、`EnemyMoveToPlayerJob`、`EnemyAttackData` 和 `EnemyAttackSystem`，通过高生命、较慢移动和强化接触伤害体现 Boss 强度。
- Boss 远程部分由 `BossOneBarrageSystem` 独立管理，按冷却以玩家方向为起点发射环形弹幕。
- Boss 弹幕复用 `YuanChengEnemyBullet` 的移动、生命周期、命中、伤害缓冲、无敌检查和销毁逻辑；Boss 不复制一套新的子弹实现。
- 当前第一阶段默认参数为：生命 1000、移动速度 1.5、接触伤害 40、接触冷却 1 秒、弹幕冷却 3 秒、弹幕数量 8、弹幕伤害 15。
- 当前 Boss 为单阶段最小可运行版本；护盾、召唤、多阶段和特殊技能在完成基础战斗验证后再扩展。
- `BossOneAuthoring.BossName` 保存 Boss 的 Inspector 显示名称，烘焙到 `BossOneData.BossName` 的 `FixedString64Bytes`，供后续 Boss 血条和信息 UI 使用。

### UI 架构规则

- UI 采用轻量 MVVM，而不是让 MonoBehaviour View 直接查询或修改 ECS。
- ECS 是权威 Model；ECS-to-UI Bridge 负责读取运行时状态并转换为 ViewModel 数据。
- ViewModel 只保存 UI 需要的托管数据、可见状态和用户命令事件，不引用 `EntityManager`、`Entity` 或具体 View。
- View 只负责绑定 ViewModel、刷新文本/图片/按钮状态和转发用户输入。
- UI 交互通过 Command 进入 Bridge 或 ECS 系统，避免 View 直接写入游戏组件；这为未来联机命令同步保留边界。
- UI 预制体使用懒加载：首次使用时实例化到运行时 UI 根节点，隐藏时默认缓存，场景切换或明确释放时销毁。
- UI 面板和卡牌/槽位子资源统一放入 YooAsset `UIPrefab` 包；UIManager 按 `UiPanelId` 和资源地址懒加载，并分别缓存面板实例与已加载资源，不再持有 Inspector 预制体引用。
- UI 迁移顺序为：升级卡牌、玩家 HUD、波次 HUD、Boss 血条、暂停和结算界面。
- `GameHudView/PlayerStatus` 首先同步玩家生命、经验、等级和金币；`AvatarIcon` 保留为后续多角色头像入口。
- `PlayerStatusBridge` 使用安全的玩家单例查询；玩家实体尚未加载或数量不符合单机预期时不刷新 UI，避免场景切换阶段抛出异常。
- 场景中的 UI 根 Canvas 必须保持非零缩放；当前 `GameScene` 使用 `(1, 1, 1)`，避免整个 HUD 因父节点缩放为零而不可见。
- UI Bridge 销毁查询时必须检查所属 Entities World 的 `IsCreated`；World 已先销毁时跳过 `EntityQuery.Dispose()`，避免停止 Play Mode 的重复释放异常。
- `WaveStatusView` 通过 `WaveStatusBridge` 同步当前波次编号、波次剩余时间和剩余敌人数量；剩余敌人定义为本波未生成数量加场上未死亡敌人数量。
- 波次 HUD 的倒计时来自当前 `EnemyWaveDefinition.WaveDuration - EnemyWaveState.WaveElapsedTime`；持续时间为 `0` 时不显示倒计时，显示波次进行中状态。
- 波次 HUD 分开处理 `EnemyWaveState.IsWaveEnded` 和 `IsFinished`：单波结束等待下一波时显示波次结束，整场波次完成时同样结束显示但保留最终状态边界。
- `NotifyView` 由 `NotifyBridge` 监听 `CurrentWaveNumber` 变化；每个波次只显示一次开始通知，普通波次为“第N波次开始”，`BossCount > 0` 时追加“高危Boss出现”，通知持续 2 秒后隐藏。
- `BossStatusView` 由 `BossStatusBridge` 查询存活的 Boss ECS 实体；Bridge 读取 `BossOneData.BossName`、`CharacterCurrentHp` 和 `CharacterMaxHp` 后写入 `BossStatusViewModel`，View 只负责显示名称和血条。
- Boss 的 `CharacterDead` 启用或场上没有存活 Boss 时，`BossStatusView` 隐藏名称和血条；根节点与 Bridge 保持激活，确保后续 Boss 出现时可以重新显示。
- `OverlayLayer/UpgradeAttrPanel` 使用 `UpgradeAttrPanelBridge` 读取 ECS 卡牌选项和 `PlayerGold`，`UpgradeAttrPanelViewModel` 保存四张属性卡、刷新费用和可见状态，`UpgradeAttrPanelView` 只创建卡牌控件并刷新文本。
- 属性升级面板只有在本波产生了待处理升级次数且波次进入结束状态后才显示；本波没有升级时不创建或显示属性卡。
- `UpgradeCardPoolEntry.PoolType` 将卡池分为 `Attribute` 与 `Shop` 两个逻辑牌堆。当前属性面板只抽 `Attribute`，武器和道具统一保留给后续 `ShopPanel`。
- `PlayerUpgradeRefreshState` 是刷新费用的权威 ECS 状态，默认费用 1 金币，每次刷新后翻倍；UI 只展示该值，不在 View 中自行记账。
- `UpgradeAttrPanelView` 读取刷新按钮文本时只接受包含 `{cost}` 的原始模板；Bridge 与 View 的 `Awake` 顺序不确定时，不能把已经渲染的旧费用文本当成模板。
- 属性卡每轮最多四张且本轮无放回抽取；选卡后减少一次 `PendingSelections`，若仍有待选次数则在波次结束状态下继续生成下一轮，全部选择完成后波次系统才继续切波。
- `UpgradeCardDefinition` 的 `Icon` 和 `Price` 是卡牌展示与商店经济配置；`Price` 仅由商店购买读取，属性升级面板不扣卡牌售价。
- `UpgradeShopPanel` 只从 `UpgradeCardPoolType.Shop` 抽取武器/道具牌；卡牌显示使用 `UpgradeWeaponCardView` 或 `UpgradeItemCardView`，卡牌描述写入 `CardDescriptionText`，效果说明写入 `CardEffectText`，购买按钮的 `{cost}` 使用 SO 的 `Price` 替换。
- 商店刷新只替换未锁定卡牌；锁定状态保存在 `ShopCardOption.IsLocked`，跨刷新和下一波继续保留。每波首次打开商店时未锁定牌会重新补齐，锁定牌不会被移除。
- 玩家购买武器复用 `WeaponCardEffectRegistry` 的解锁/升级处理；道具当前复用属性效果处理器，通过 `AttributeType` 和 `AttributeValue` 修改玩家属性。后续复杂道具可扩展独立 `ItemEffectHandler`。
- 玩家拥有卡牌通过 `PlayerOwnedCard` 保存，商店栏位限制为武器最多 6 个、道具最多 10 个；已有武器再次购买视为升级，不额外占用栏位。
- `PlayerAttrView` 使用共享 `PlayerAttributePanelBridge` 实时读取 `CharacterMoveSpeed`、`PlayerExpPickInfo` 和 `CharacterMaxHp`，因此属性卡和道具购买后的数值会同时刷新。
- 波次结束后先处理属性升级；待选升级全部完成后打开商店。商店打开期间波次系统暂停清波计时，只有玩家点击 `ButtonGoNext` 写入 `PlayerShopCommand.ContinueRequested` 才放行下一波。

### 玩家经验与金币数据规则

- `ExperienceAndGoldPickupAuthoring` 负责玩家经验吸附配置、等级进度和升级事件；`PlayerAuthoring` 负责 `PlayerGold` 组件、玩家初始金币配置和初始化。
- `ExperienceAndGoldAuthoring` 只挂在敌人身上，负责敌人死亡后的经验球和金币生成数据，不用于添加玩家属性。
- 玩家金币使用 `PlayerGold` ECS 组件保存，值为非负整数；Baker 只初始化 `InitialGold`，金币增加、减少和消费由后续专门系统处理。
- 金币掉落和金币拾取不与经验球逻辑混写，后续应使用独立的金币数据组件、预制体和拾取系统。
- `GoldCoinBall` 与经验球预制体一样只负责外观。敌人死亡时，`ExperienceDropSpawnSystem` 为新生成的金币动态添加 `GoldOrbValue` 和禁用的 `DestroyEntityFlag`；`GoldPickupSystem` 放在 `ExperienceAndGoldPickupAuthoring.cs` 中，复用玩家拾取参数，将金币写入 `PlayerGold` 后走统一销毁流程，并对手动创建的无标记金币保留 ECB 销毁兜底。
- 金币预制体、敌人金币掉落配置和金币 UI 分阶段接入，金币拾取系统不依赖尚未制作的金币预制体。

### 武器配置与成长数据边界

- 武器和子弹的 ScriptableObject/Inspector 配置是设计时基础模板，不作为玩家存档，也不在运行时直接修改。
- 武器基础冷却、基础索敌范围、子弹基础速度、子弹基础伤害和子弹 Prefab 统一由 `WeaponAndBulletSO` 提供。
- 武器卡只保存 `WeaponId` 和局内加成，例如冷却缩减、索敌范围增加、子弹速度增加和伤害增加。
- 玩家永久成长数据（例如天赋等级、永久属性加成和武器解锁）独立保存，不写回武器配置资源。
- 玩家 Entity 上的武器组件保存当前对局的运行时数值；对局开始时由“基础模板 + 永久成长”初始化，局内卡牌只修改这份运行时数据。
- 对局结束时不把局内卡牌加成写入永久成长，避免不同对局之间相互污染。
- 单机阶段可使用本地存档；接入 Fantasy 后，永久成长应迁移到服务端权威数据或数据库。

## 8. Fantasy 协议方向

第一版使用 Outer 协议和普通房间消息：

```text
C2G_CreateRoomRequest / G2C_CreateRoomResponse
C2G_JoinRoomRequest / G2C_JoinRoomResponse
C2G_ReadyMessage
C2G_StartGameRequest / G2C_StartGameResponse
C2G_PlayerInputMessage
G2C_RoomStateMessage
G2C_WorldSnapshotMessage
G2C_PlayerLeaveMessage
G2C_GameResultMessage
```

第一版不引入 Roaming、Address 和多服务器路由。等单服务器房间同步稳定后，再根据实际需要扩展。

## 9. 一个月开发顺序

### 第 1 周：单机核心循环

- 整理当前 ECS 文件结构
- 修复玩家、敌人、子弹和伤害流程
- 完成三种武器
- 完成三种敌人
- 完成波次、经验和升级
- 完成死亡、复活和结算

### 第 2 周：单机工程化与性能

- 固定 Tick 游戏逻辑
- 对象池和实体生命周期
- 同屏实体测试
- 性能基准和调试数据
- 为网络输入和权威状态预留数据结构

### 第 3 周：Fantasy 双人房间

- 创建 Fantasy Server 项目
- 接入 Fantasy.Unity
- 定义并导出协议
- 创建房间、加入、准备和开始
- 同步玩家输入和玩家状态
- 服务端生成并管理敌人

### 第 4 周：预测和展示

- 本地玩家预测
- 快照插值
- 服务端确认和误差校正
- 基础网络调试面板
- 联机演示场景
- 项目架构文档和性能数据

MongoDB、断线重连和完整回滚在核心 Demo 稳定后接入，不允许提前阻塞单机玩法和双人同步。

## 10. 开发协作原则

- 每次先解释设计，再修改代码。
- 每个模块先完成最小可运行版本，再扩展复杂能力。
- 网络协议先定义，再生成代码，再写 Handler 和客户端调用。
- 不直接修改 Fantasy 生成代码。
- 不把 Session、序列化对象和网络线程数据直接放进 Burst ECS 组件。
- 每完成一个阶段都进行可运行验证。
- 所有重要架构决定都同步写入 `Doc`。

### 10.1 网络开发教学型协作模式

项目作者目前没有网络游戏开发经验。后续 Fantasy、房间、同步、预测、快照、服务端权威和数据库相关开发，默认采用“边开发、边教学”的协作方式，不能把作者当作已经熟悉网络游戏术语和框架生命周期的开发者。

每次涉及网络功能时，修改代码前必须先说明：

- 这个功能要解决的实际游戏问题是什么。
- 客户端、服务器、Session、房间、Entity、Scene 和协议消息分别负责什么。
- 数据从客户端发出到服务器处理，再返回客户端的完整流向。
- 为什么选择当前 Fantasy 接口和消息类型。
- 哪些状态必须由服务器决定，哪些内容客户端只能预测或表现。
- 如果存在其他方案，它们为什么暂时不选，以及会带来什么代价。
- 本次实现的范围、暂不实现的部分和后续扩展方向。
- 如何启动、操作、观察日志和验证成功或失败。

代码实现后必须继续解释：

- 新增文件、类型、字段和方法各自的职责。
- Handler、Session、协议生成代码和 ECS Bridge 如何连接。
- 一次请求、推送、断线或错误发生时，系统按什么顺序运行。
- 常见错误的表现、原因和排查方式。
- 本次验证覆盖了什么，哪些仍需要在 Unity 或双客户端环境中验证。

教学节奏遵循“概念 -> 最小例子 -> 项目代码 -> 运行验证 -> 复盘”的顺序。优先使用小而完整的切片，例如先跑通连接和请求响应，再加入房间，再同步一个玩家的位置，最后才接入完整战斗。不得为了追求开发速度跳过关键概念解释；如果代码中出现作者尚未学习过的网络术语，必须在当次说明中用项目上下文解释，而不是只给出术语名称。
## V2 待执行补充：自定义角色 Shader 消融适配

- [ ] 美术资源替换后检查角色原始 Shader 类型和源码可用性。
- [ ] 对有源码的自定义 Shader 移植死亡消融逻辑。
- [ ] 保留原 Shader 的贴图、法线、光照、动画和特殊效果。
- [ ] 增加 `_DissolveAmount`、噪声缩放、边缘宽度和边缘颜色等参数。
- [ ] 将自定义 Shader 的消融参数接入 ECS/Entities Graphics。
- [ ] 验证玩家、敌人和 Boss 的消融表现、阴影、深度和材质兼容性。
- [ ] 对没有 Shader 源码的资源制作独立的消融 Shader 变体。
## 武器卡描述与处理器扩展约定

- 首次获得武器时，卡牌的 `WeaponBaseDescription` 使用 `WeaponAndBulletSO` 的基础配置值；通用字段直接通过 `CardDescriptionReplace` 替换。
- 新增基础描述字段时，必须同步完成 SO 配置、Baker 烘焙到 ECS 卡牌数据，以及描述格式化器的占位符映射。
- 已有武器抽到升级卡时，使用该武器实体的当前运行值作为 `Old`，在组件副本上应用卡牌效果后的值作为 `New`；UI 预览不能提前写回实体。
- 每种武器的升级规则、组件创建和升级描述值由对应的 `WeaponCardEffectHandler<TWeapon>` 子类实现；通用父类只负责解锁/升级流程。
- 新武器必须在 `WeaponCardEffectRegistry` 中注册自己的 `WeaponId`，后续重构也必须保留上述基础值、运行时值和描述预览的数据边界。

## 道具卡效果配置约定

- 属性卡继续使用 `AttributeType` 和 `AttributeValue` 表示单条属性加成。
- 道具卡使用 `ItemEffects` 列表表示多条属性修改，每条效果由属性类型和数值组成；正数增加、负数减少。
- 道具效果在 Baker 阶段写入该卡专属 `CardConfigEntity` 的 `ItemAttributeEffect` Buffer，购买时由 `CardEffect` 逐条应用。
- 旧道具资源如果没有配置 `ItemEffects`，运行时兼容使用旧版单属性字段；新道具应优先配置 `ItemEffects`。
- `ItemDescription` 只负责 UI 展示，实际效果以 `ItemEffects` 为准。

## UI 资源引用约定

- 当前阶段由 `UIManager` 统一持有商店卡牌和栏位预制体引用。
- `UpgradeShopPanelBridge` 只负责 ECS/UI 状态转换，并将资源引用转发给 View。
- `UpgradeShopPanelView` 不在 Inspector 中重复保存卡牌预制体，而是通过 `Configure` 接收运行时引用。
- 后续接入 YooAsset 时，替换 UIManager 的资源获取逻辑即可，商店 View 的实例化逻辑不需要重新绑定场景字段。

## 玩家运行时生成约定

- `GameScene` 的 SubScene 不再直接承担玩家实体实例；场景只保存 `PlayerSpawnAuthoring` 生成配置。
- `PlayerSpawnAuthoring` 使用 Entities 1.3 的 `EntityPrefabReference` 登记 `Player.prefab`，`PlayerSpawnSystem` 在运行时等待 `PrefabLoadResult` 后通过 ECS 实例化玩家。
- 旧场景玩家对象必须保持禁用，避免同时存在多个 `PlayerTag`，破坏输入、波次、经验金币和 UI 的单例查询。
- 当前单机生成的实体增加 `LocalPlayerTag`；联机阶段远程实体增加 `RemotePlayerTag` 并由网络生成入口传入玩家 ID、出生点和初始状态。
- YooAsset 的普通 `GameObject` 加载和 ECS EntityPrefab 加载是两条不同管线。普通 `LoadAssetAsync<GameObject>` 不会触发 Baker，不能直接用来实例化 DOTS 玩家；需要通过 Entities 的预烘焙实体场景/Prefab 管线交付玩家资源。
