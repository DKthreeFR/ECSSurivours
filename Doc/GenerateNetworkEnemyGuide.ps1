$ErrorActionPreference = 'Stop'

# 生成可单步阅读的网络怪物教程。源码直接来自工作区，避免文档中的行号与实际代码脱节。
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $PSScriptRoot 'NetworkEnemyGuide.html'

function Encode([string]$value) { [System.Net.WebUtility]::HtmlEncode($value) }
function Slug([string]$path) {
    $value = $path -replace '[^A-Za-z0-9]+', '-'
    $value.Trim('-').ToLowerInvariant()
}
function Lines([string]$path) {
    $full = Join-Path $root ($path -replace '/', '\')
    if (-not (Test-Path -LiteralPath $full)) { throw "Missing source file: $path" }
    @(Get-Content -LiteralPath $full)
}
function Code([string]$path) {
    $id = Slug $path
    $source = Lines $path
    $builder = [System.Text.StringBuilder]::new()
    for ($i = 0; $i -lt $source.Count; $i++) {
        $number = $i + 1
        $null = $builder.Append('<span class="line" id="' + $id + '-line-' + $number + '"><span class="no">' + $number + '</span><span class="txt">' + (Encode $source[$i]) + "</span></span>`n")
    }
    '<pre class="code"><code>' + $builder.ToString() + '</code></pre>'
}
function Ref([string]$path, [int]$line, [string]$label) {
    '<a class="ref" href="#' + (Slug $path) + '-line-' + $line + '">' + (Encode ($label + '  L' + $line)) + '</a>'
}
function Details([string]$path, [string]$role, [string]$question) {
    '<details class="source"><summary>' + (Encode $path) + '</summary><p class="source-note"><b>作用：</b>' + (Encode $role) + '<br><b>阅读时要问：</b>' + (Encode $question) + '</p>' + (Code $path) + '</details>'
}

$files = @(
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyComponents.cs',
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySnapshot.cs',
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyPresentationConstants.cs',
    'Assets/Scripts/FantasyNetScripts/Enemy/G2C_EnemySnapshotMessageHandler.cs',
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs',
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyPositionSyncSystem.cs',
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitIntent.cs',
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs',
    'Assets/Scripts/Weapon/CircleBulletWeapon.cs',
    'Assets/Scripts/Weapon/AreaBulletWeapon.cs',
    'Assets/Scripts/Authoring/BulletAuthoring/StraightBulletAuthoring.cs',
    'Assets/Scripts/EnemyWave/EnemyWaveAuthoring.cs',
    'Assets/Scripts/EnemyWave/EnemyWaveComponents.cs',
    'Assets/Scripts/EnemyWave/EnemyWaveSystem.cs',
    'Assets/Scripts/Authoring/EnemyAuthoring/EnemyAuthoring.cs',
    'Assets/Scripts/Authoring/EnemyAuthoring/EnemySpawnerAuthoring.cs',
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto',
    'ECSSurvioursServer/Server/Entity/Enemy/Enemy.cs',
    'ECSSurvioursServer/Server/Entity/Enemy/EnemySimulationState.cs',
    'ECSSurvioursServer/Server/Entity/Room/Room.cs',
    'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs',
    'ECSSurvioursServer/Server/Hotfix/Room/C2G_StartRoomRequestHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/Enemy/EnemyConstants.cs',
    'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs',
    'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySnapshotBroadcastHelper.cs',
    'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/PlayerInput/C2G_PlayerInputMessageHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/Movement/PlayerMovementSimulationRunner.cs'
)

$css = @'
:root{--bg:#0c1118;--panel:#131c28;--panel2:#182536;--ink:#e8eef6;--muted:#aab9c9;--line:#2b3b50;--cyan:#69d8ff;--green:#7ee2a8;--amber:#ffd479;--pink:#ff9fbe;--code:#0a0f15}*{box-sizing:border-box}body{margin:0;background:linear-gradient(135deg,#0c1118,#101a27 52%,#0d151f);color:var(--ink);font:15px/1.75 system-ui,-apple-system,"Segoe UI","Microsoft YaHei",sans-serif}main{max-width:1360px;margin:0 auto;padding:32px 24px 80px}h1{font-size:34px;line-height:1.2;margin:0 0 12px;color:#fff}h2{font-size:25px;margin:42px 0 12px;color:var(--cyan);border-bottom:1px solid var(--line);padding-bottom:7px}h3{font-size:19px;margin:28px 0 8px;color:var(--amber)}p{margin:9px 0;color:var(--muted)}strong,b{color:var(--ink)}a{color:var(--cyan)}code,.tag{border:1px solid #3b6380;background:#12293a;border-radius:4px;padding:0 5px}.lead{font-size:18px;max-width:1050px}.nav{position:sticky;top:0;z-index:5;background:#0d151fe8;backdrop-filter:blur(10px);border:1px solid var(--line);padding:12px;margin:20px 0;display:flex;flex-wrap:wrap;gap:7px}.nav a{font-size:13px;padding:4px 8px;border-radius:4px;background:#172331;text-decoration:none}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px}.card,.trace,.note,.warning{background:var(--panel);border:1px solid var(--line);border-radius:8px;padding:14px}.card b{display:block;color:var(--green);margin-bottom:4px}.flow{display:flex;flex-wrap:wrap;align-items:center;gap:7px;margin:14px 0}.flow .box{background:var(--panel2);border:1px solid #3d566e;border-radius:6px;padding:9px 11px}.arrow{color:var(--pink);font-size:20px}.trace{margin:14px 0;border-left:4px solid var(--cyan)}.trace .step-title{color:var(--green);font-weight:700;font-size:17px}table{border-collapse:collapse;width:100%;margin:12px 0;background:var(--panel)}th,td{border:1px solid var(--line);padding:8px 10px;text-align:left;vertical-align:top}th{color:var(--amber);background:#172332}.warning{border-color:#7b5b37;background:#2a2116}.note{border-color:#346b72;background:#12252b}.source{margin:12px 0;background:#111a25;border:1px solid var(--line);border-radius:7px;scroll-margin-top:70px}.source summary{cursor:pointer;padding:11px 13px;color:var(--cyan);font-weight:700}.source-note{padding:0 13px 8px}.code{margin:0;overflow:auto;max-height:640px;background:var(--code);border-top:1px solid var(--line);padding:10px 0;font:12px/1.55 ui-monospace,SFMono-Regular,Consolas,"Cascadia Code",monospace}.line{display:block;min-width:max-content;padding-right:18px}.line:target{background:#3d3519;box-shadow:inset 4px 0 var(--amber)}.no{display:inline-block;width:52px;text-align:right;padding-right:14px;color:#60748a;user-select:none;border-right:1px solid #1c2b3b;margin-right:12px}.txt{color:#d8e1eb}.kpi{font-size:28px;color:var(--green);font-weight:700}.footer{margin-top:42px;border-top:1px solid var(--line);padding-top:18px;color:var(--muted)}
'@

$nav = '<nav class="nav"><a href="#map">总图</a><a href="#authority">权威边界</a><a href="#tick">固定 Tick</a><a href="#snapshot">快照</a><a href="#bridge">Bridge</a><a href="#ecs">ECS</a><a href="#interpolation">插值</a><a href="#combat">命中死亡</a><a href="#source">完整源码</a></nav>'

$html = @"
<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Network Enemy Guide - 逐行执行版</title><style>$css</style></head><body><main>
<h1>V1 联机怪物：从服务端生成到客户端 ECS、插值、命中和死亡的逐行执行全流程</h1>
<p class="lead">这份文档把一只网络敌人的完整生命周期拆成可以单步调试的代码跳转：服务端何时创建 Enemy、它如何移动、怎样广播完整快照、客户端如何把消息复制到 ECS、怎样生成/更新/清理远端实体、为什么要插值，以及武器碰撞如何最终变成服务端扣血和死亡。</p>
<div class="warning"><b>核心边界：</b>服务器决定敌人是否存在、位置、朝向、类型和生命值；客户端负责把这些权威数据变成画面。客户端的 Physics 碰撞只能提出“我尝试命中了 EnemyId”的意图，不能提交伤害值或直接修改网络敌人的 HP。</div>
$nav
<section id="map"><h2>1. 总图：一只敌人从出生到死亡经过哪些代码</h2>
<div class="flow"><div class="box">房主 Start RPC 成功</div><div class="arrow">→</div><div class="box">EnemySimulationRunner.Start</div><div class="arrow">→</div><div class="box">Scene RepeatedTimer</div><div class="arrow">→</div><div class="box">RunTick</div><div class="arrow">→</div><div class="box">Spawn/Move/Overlap</div><div class="arrow">→</div><div class="box">EnemySnapshotBroadcastHelper</div><div class="arrow">→</div><div class="box">G2C_EnemySnapshotMessage</div><div class="arrow">→</div><div class="box">G2C Handler</div><div class="arrow">→</div><div class="box">NetworkManager 纯值列表</div><div class="arrow">→</div><div class="box">ECS Bridge Buffer</div><div class="arrow">→</div><div class="box">NetworkEnemySpawnSystem</div><div class="arrow">→</div><div class="box">插值显示</div></div>
<table><tr><th>对象</th><th>属于谁</th><th>保存什么</th><th>不能混淆</th></tr><tr><td>服务端 <code>Enemy : Fantasy.Entity</code></td><td>服务端 Scene</td><td>EnemyId、类型、权威位置、HP</td><td>不是 Unity ECS Entity</td></tr><tr><td>协议 <code>EnemyState</code></td><td>网络传输</td><td>一份可序列化的敌人状态</td><td>不是长期保存对象</td></tr><tr><td><code>NetworkEnemySnapshot</code></td><td>客户端 C# 网络层</td><td>消息复制后的纯值</td><td>不保存 Session 或 Entity</td></tr><tr><td><code>NetworkEnemyState</code></td><td>客户端 ECS Buffer</td><td>Job/System 可读取的 unmanaged 数据</td><td>不是服务端实体</td></tr><tr><td><code>NetworkEnemyTag</code> 实体</td><td>客户端画面</td><td>远端敌人的模型、Transform、插值和显示 HP</td><td>不拥有服务端权威</td></tr></table>
<p>入口跳转：$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/C2G_StartRoomRequestHandler.cs' 55 'Playing 后启动 Enemy 模块') → $(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 15 'Start') → $(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 76 'RunTick')。</p></section>

<section id="authority"><h2>2. 为什么敌人必须由服务端生成</h2>
<p>如果两个客户端各自刷怪，网络延迟、随机数和帧率差异会让双方的 EnemyId、数量和位置逐渐不同。现在的设计让客户端只提供表现资源注册表；服务端用自己的波次规则生成实体，所有客户端接收同一份结果。</p>
<div class="trace"><div class="step-title">2.1 服务端实体是权威状态容器</div><p><code>Enemy</code> 继承 Fantasy 的服务端 Entity，ID 由服务端生成。房间的 <code>Enemies</code> 字典保存当前对局仍存在的敌人；客户端永远不创建这个服务端 Entity。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Entity/Enemy/Enemy.cs' 15 'Enemy 说明')、$(Ref 'ECSSurvioursServer/Server/Entity/Room/Room.cs' 45 'Room.Enemies')。</p></div>
<div class="trace"><div class="step-title">2.2 客户端旧刷怪系统在联机时主动退出</div><p>本地 <code>EnemySpawnSystem</code> 检测到有效的 <code>NetworkPlayerIdentity</code> 后直接 return；联机不会再执行旧的客户端刷怪。单机没有有效网络身份，所以原有单机逻辑仍然继续。</p><p>入口：$(Ref 'Assets/Scripts/Authoring/EnemyAuthoring/EnemySpawnerAuthoring.cs' 82 '联机分支')。</p></div>
<div class="trace"><div class="step-title">2.3 客户端波次 SO 的网络职责</div><p><code>EnemyWaveAuthoring</code> 把 SO 烘焙成 ECS Buffer，同时登记 EnemyType 到本地 ECS Prefab 的映射。它让客户端知道“收到 Type=1 应该显示哪个预制体”，但不决定服务端何时刷怪。</p><p>入口：$(Ref 'Assets/Scripts/EnemyWave/EnemyWaveAuthoring.cs' 21 '创建 Buffer')、$(Ref 'Assets/Scripts/EnemyWave/EnemyWaveAuthoring.cs' 23 '网络注册表')、$(Ref 'Assets/Scripts/EnemyWave/EnemyWaveAuthoring.cs' 117 'AddNetworkPrefab')。</p></div></section>

<section id="tick"><h2>3. 服务端固定 Tick：每一拍实际执行什么</h2>
<p>当前敌人模块是 10Hz：每 0.1 秒执行一次。固定 Tick 的意义是让生成、移动、碰撞近似、广播都有稳定节奏，不依赖某个客户端的渲染帧率。</p>
<div class="trace"><div class="step-title">3.1 开始对局时创建一个 Scene 级循环</div><p><code>EnemySimulationRunner.Start</code> 先清理房间旧敌人，然后在服务端 Scene 上创建一个重复定时器。它是所有房间共享的时钟，房间是否执行由每个房间自己的 State 决定。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 15 'Start')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 18 'ResetRoom')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 28 'RepeatedTimer')。</p></div>
<div class="trace"><div class="step-title">3.2 一个 Tick 遍历所有房间，但只处理 Playing</div><p><code>RunTick</code> 先增加全局 ServerTick，再遍历 RoomManager 的房间字典。未进入 Playing 的房间 continue，因此一个房间在选择阶段等待，不会影响另一个正在游戏的房间。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 76 'RunTick')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 80 '遍历房间')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 82 'Playing 判断')。</p></div>
<div class="trace"><div class="step-title">3.3 Tick 内顺序：移动 → 生成 → 广播</div><p>同一 Tick 中先移动已有敌人，再尝试生成下一只，最后广播完整状态。客户端收到的快照因此包含这次 Tick 已经完成的结果。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 87 'Tick 顺序')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 91 '广播')。</p></div>
<div class="trace"><div class="step-title">3.4 SpawnNextEnemy 创建服务端 Enemy</div><p>服务端读取 <code>EnemyConstants.Waves</code> 的类型、数量、间隔和出生距离，使用房间自己的随机状态计算出生点，然后 <code>Entity.Create&lt;Enemy&gt;(room.Scene)</code> 创建实体并放入 <code>room.Enemies</code>。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemyConstants.cs' 67 '波次规则')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 99 'SpawnNextEnemy')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 119 'Create Enemy')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 127 '加入房间字典')。</p></div>
<div class="trace"><div class="step-title">3.5 MoveEnemies 只读取服务端玩家位置</div><p>服务端从同一房间的 RoomPlayer 找最近目标，不读取客户端 Transform。普通敌人/Boss 靠近目标，远程敌人使用自己的保持距离规则；随后 ResolveOverlaps 用水平距离近似物理分离。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 140 'MoveEnemies')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 149 '遍历敌人')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 167 '近战/Boss')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 180 '远程保持距离')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 195 'ResolveOverlaps')。</p></div>
<div class="trace"><div class="step-title">3.6 没有 Playing 房间时停止循环</div><p>所有客户端断线或房间结束后，Enemy 模块不会永远空转。断线生命周期调用 <code>StopIfNoPlayingRooms</code>，移除 Scene 定时器并释放状态。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 38 'StopIfNoPlayingRooms')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 54 '移除 Timer')。</p></div></section>

<section id="snapshot"><h2>4. 快照如何生成：服务端实体变成网络消息</h2>
<p>快照是某个服务端 Tick 时“当前仍存在的全部敌人列表”。它不是只发送变化项。完整列表的好处是：如果上一份有 EnemyId=10，而这一份没有，客户端可以明确知道 10 已经死亡或被移除。</p>
<div class="trace"><div class="step-title">4.1 proto 定义传输契约</div><p><code>G2C_EnemySnapshotMessage</code> 定义 RoomId、ServerTick 和 repeated Enemies；<code>EnemyState</code> 定义 EnemyId、EnemyType、位置、旋转、最大/当前 HP。协议不携带 Unity Prefab 或 Session。</p><p>入口：$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 187 '敌人快照消息')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 199 'EnemyState')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 202 'EnemyId')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 207 '位置')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 212 'HP')。</p></div>
<div class="trace"><div class="step-title">4.2 Broadcast 为每个 Session 创建消息</div><p>服务端遍历当前房间成员，为每个有效连接创建一份对象池消息，复制 RoomId/ServerTick，然后把 room.Enemies 的每个 Enemy 转成 EnemyState。发送后 finally Dispose 消息。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySnapshotBroadcastHelper.cs' 11 'Broadcast')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySnapshotBroadcastHelper.cs' 21 '创建消息')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySnapshotBroadcastHelper.cs' 25 '完整敌人列表')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySnapshotBroadcastHelper.cs' 32 'Send')。</p></div>
<div class="trace"><div class="step-title">4.3 客户端 Handler 只复制，不创建 ECS</div><p>Fantasy Handler 检查当前 Session 和 RoomId，之后调用 NetworkManager.SetEnemies。网络回调不直接做 ECS 结构变化，避免消息线程和 ECS 世界生命周期交错。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/G2C_EnemySnapshotMessageHandler.cs' 18 'Handler')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/G2C_EnemySnapshotMessageHandler.cs' 21 'Session 校验')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/G2C_EnemySnapshotMessageHandler.cs' 27 'RoomId 校验')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/G2C_EnemySnapshotMessageHandler.cs' 36 'SetEnemies')。</p></div>
<div class="trace"><div class="step-title">4.4 NetworkManager 复制成客户端纯值快照</div><p><code>SetEnemies</code> 忽略旧 ServerTick，清空自己的 C# 列表，再为每个协议 EnemyState 创建 NetworkEnemySnapshot。消息对象池回收后，客户端仍持有安全的普通数据。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 195 'Enemies 属性')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 370 'SetEnemies')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 373 '旧 Tick')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 389 '复制状态')。</p></div></section>

<section id="bridge"><h2>5. 网络层到 ECS Bridge：为什么要复制两次</h2>
<p>网络层使用 Fantasy Session 和托管 C# 列表，ECS/Jobs 需要 unmanaged 组件和 Buffer。Bridge 是边界：它在 Unity 主线程把 C# 快照复制成 ECS 纯值，Job/System 只读取 ECS 数据。</p>
<div class="trace"><div class="step-title">5.1 Bridge 创建唯一网络状态实体</div><p>第一次 Update 时 Bridge 创建一个 ECS 数据实体，添加 NetworkEnemySnapshotState 等组件和 NetworkEnemyState Buffer。它不是玩家，也不是服务端 Enemy，只是网络数据容器。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 48 'Update')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 55 '状态实体')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 67 '敌人 Buffer')。</p></div>
<div class="trace"><div class="step-title">5.2 只在 Tick/房间变化时重建敌人 Buffer</div><p>Bridge 读取 NetworkManager.Enemies 和 EnemyServerTick；只有 RoomId、ServerTick 或有效性改变时才 Clear 并写入 NetworkEnemyState。这样同一份快照在多个渲染帧间可重复读取，又不会每帧分配/复制。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 206 '敌人复制')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 220 '变化判断')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 224 'Buffer')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 236 '写入 NetworkEnemyState')。</p></div>
<div class="trace"><div class="step-title">5.3 ECS 只看到纯数据</div><p>ECS 系统读取 NetworkEnemySnapshotState 和 NetworkEnemyState，不接触 Session、协议 Message 或 Fantasy Entity。这个隔离让场景重载、对象池回收和 Burst 查询彼此独立。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyComponents.cs' 18 'NetworkEnemyState')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyComponents.cs' 29 '快照元数据')。</p></div></section>

<section id="ecs"><h2>6. ECS 如何创建、更新和销毁远端敌人</h2>
<div class="trace"><div class="step-title">6.1 OnCreate 等待网络 Buffer</div><p><code>NetworkEnemySpawnSystem</code> 声明只有存在 NetworkEnemySnapshotState 时才运行；这避免 GameScene SubScene 或 Bridge 尚未准备好时查询空数据。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 24 'OnCreate')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 26 'RequireForUpdate')。</p></div>
<div class="trace"><div class="step-title">6.2 OnUpdate 验证房间身份</div><p>系统读取快照元数据，再将快照 RoomId 与当前 NetworkPlayerIdentity.RoomId 比较。无效或旧房间快照不会应用；因此上一局的敌人不会污染下一局。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 29 'OnUpdate')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 34 '状态实体')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 45 '身份校验')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 47 '能否应用')。</p></div>
<div class="trace"><div class="step-title">6.3 用快照 EnemyId 清理旧实体</div><p>BuildSnapshotIds 收集当前完整列表的 EnemyId；CleanupObsoleteEnemies 遍历客户端 NetworkEnemyTag 实体，只保留同房间且仍在集合中的实体。死亡后服务端不再广播该 ID，客户端下一份快照就会触发清理。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 52 '收集 ID')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 103 '清理方法')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 114 '保留条件')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 121 '销毁组')。</p></div>
<div class="trace"><div class="step-title">6.4 已存在的敌人只更新 HP 和插值目标</div><p>ApplySnapshot 按 EnemyId 查找已有实体。找到后调用 UpdateExistingEnemy：SetHealth 更新权威 HP；新的服务端位置/旋转写入插值状态，重复或旧 ServerTick 不重置插值。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 128 'ApplySnapshot')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 148 '查已有实体')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 163 '更新')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 190 'Tick 顺序')。</p></div>
<div class="trace"><div class="step-title">6.5 缺失的敌人按 EnemyType 选择本地预制体</div><p>客户端注册表把 EnemyType 映射到 ECS Prefab。CreateRemoteEnemy 用 ECB 实例化，移除 EnemyTag 和服务端 AI 组件，添加 NetworkEnemyTag、NetworkEnemyIdentity、NetworkEnemyHealth 和插值组件，再把地面坐标转换为模型中心的显示坐标。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 137 '读取注册表')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 142 '按类型查找')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 243 '创建远端敌人')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 247 '实例化')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 255 '网络标签')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 268 '显示坐标')。</p></div>
<div class="trace"><div class="step-title">6.6 ECB Playback 完成结构变化</div><p>敌人 Spawn 系统把创建、删除、添加组件等结构变化写入 ECB，最后在 OnUpdate 末尾 Playback。这里没有把延迟实体保存到组件中，因此与远端武器显示系统的 Index=-1 问题不同。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 54 '创建 ECB')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 64 'Playback')。</p></div></section>

<section id="interpolation"><h2>7. 插值：为什么服务端 10Hz 画面仍然平滑</h2>
<p>服务端每 0.1 秒给一个目标位置。如果每次直接写 LocalTransform，画面会每 0.1 秒跳一次。客户端保存 From/Target 两个快照，使用渲染帧时间在它们之间过渡；这只改变显示，不改变服务端位置。</p>
<div class="trace"><div class="step-title">7.1 创建时用第一份权威位置初始化</div><p>CreateInterpolation 把 FromPosition 和 TargetPosition 都设为第一份快照位置，From/TargetRotation 也相同，避免敌人第一次生成时从原点滑过来。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 227 'CreateInterpolation')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 231 '初始化')。</p></div>
<div class="trace"><div class="step-title">7.2 新快照到达时推进插值区间</div><p>UpdateExistingEnemy 把旧 Target 变成新的 From，把新快照写成 Target，按 Tick 间隔计算 Duration；旧 Tick 被忽略，网络抖动时最长插值时间被限制。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 200 'From/Target')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 206 'Duration')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyComponents.cs' 98 '插值常量')。</p></div>
<div class="trace"><div class="step-title">7.3 每个 ECS 帧 Lerp/Slerp</div><p>PositionSyncSystem 每帧累加 ElapsedSeconds，计算 0~1 的 factor，用 math.lerp 插值位置、math.slerp 插值旋转。它不生成敌人，也不读取网络 Session。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyPositionSyncSystem.cs' 21 'OnUpdate')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyPositionSyncSystem.cs' 34 '累加时间')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyPositionSyncSystem.cs' 39 '位置插值')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyPositionSyncSystem.cs' 43 '旋转插值')。</p></div></section>

<section id="combat"><h2>8. 从武器碰撞到服务端死亡：完整命中链路</h2>
<div class="trace"><div class="step-title">8.1 远端敌人保留触发检测需要的物理组件</div><p>客户端远端敌人被配置为运动学实体：保留 Collider/PhysicsVelocity 以便本地武器检测，但移除 EnemyTag 和敌人自身 AI，不能让客户端物理改变权威位置。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 252 '物理边界')、$(Ref 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 283 '运动学配置')。</p></div>
<div class="trace"><div class="step-title">8.2 ECS 武器命中时写 NetworkEnemyHitIntent</div><p>直线、环绕和领域武器识别 NetworkEnemyTag + NetworkEnemyIdentity。命中网络敌人时只向本地玩家的 Buffer 写 EnemyId；单机敌人仍走 DamageThisFrame，不影响单机逻辑。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitIntent.cs' 6 '命中意图')、$(Ref 'Assets/Scripts/Weapon/CircleBulletWeapon.cs' 304 'Circle 网络目标')、$(Ref 'Assets/Scripts/Weapon/CircleBulletWeapon.cs' 319 '写入 EnemyId')、$(Ref 'Assets/Scripts/Weapon/AreaBulletWeapon.cs' 108 'Area 网络目标')、$(Ref 'Assets/Scripts/Authoring/BulletAuthoring/StraightBulletAuthoring.cs' 132 'Straight 网络目标')。</p></div>
<div class="trace"><div class="step-title">8.3 NetworkEnemyHitSender 把 ECS 数据转成 Fantasy 消息</div><p>MonoBehaviour 在主线程读取 Buffer，确认连接、房间、Playing 状态，并按 EnemyId 去重；然后调用生成的 <code>Session.C2G_EnemyHitMessage(enemyId)</code>。Job 不直接操作 Session，单机时网络适配器直接退出。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs' 24 'Update')、$(Ref 'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs' 44 '发送前校验')、$(Ref 'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs' 53 '遍历意图')、$(Ref 'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs' 63 '发送消息')、$(Ref 'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs' 68 '清空 Buffer')。</p></div>
<div class="trace"><div class="step-title">8.4 服务端重新验证，而不是相信客户端碰撞</div><p>Handler 从 Session 反查 RoomPlayer，确认房间 Playing，确认 EnemyId 属于该房间且仍存活，再按服务端保存的 X/Z 位置检查攻击范围。客户端没有提交伤害值，因此不能伪造伤害。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 24 'Session 反查')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 33 'Playing 校验')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 40 'EnemyId 校验')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 59 '距离校验')。</p></div>
<div class="trace"><div class="step-title">8.5 服务端扣血、删除实体，下一份快照完成同步</div><p>服务端按 EnemyConstants.HitDamage 扣血；同一玩家同一服务端 Tick 对同一 EnemyId 去重。HP 归零时从 room.Enemies 移除并 Dispose。下一份完整快照不再包含该 ID，客户端 CleanupObsoleteEnemies 销毁显示实体。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 50 '去重')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 69 '扣血')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 81 '死亡移除')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySnapshotBroadcastHelper.cs' 25 '下一份完整快照')。</p></div></section>

<section id="check"><h2>9. 按日志验收的顺序</h2><table><tr><th>操作</th><th>服务端应观察</th><th>客户端应观察</th></tr><tr><td>房主成功进入 Playing</td><td>Simulation timer started</td><td>Bridge 有效、Enemy ECS 状态实体出现</td></tr><tr><td>固定 Tick 运行</td><td>Spawned、Snapshot broadcast</td><td>收到 Enemy snapshot，SpawnSystem 生成实体</td></tr><tr><td>敌人移动</td><td>服务端 Position/Rotation 变化</td><td>PositionSyncSystem 平滑插值</td></tr><tr><td>武器命中</td><td>Hit accepted，HP 下降</td><td>发送命中意图；下一份快照 HP 更新</td></tr><tr><td>敌人死亡</td><td>Enemy killed，room.Enemies 删除</td><td>快照不含 EnemyId，远端实体清理</td></tr><tr><td>所有玩家断线</td><td>停止 Enemy timer，房间/敌人释放</td><td>Bridge 状态失效，客户端实体清理</td></tr></table><div class="note"><b>调试方法：</b>按“ServerTick=同一个值”把服务端日志、客户端 NetworkManager 日志和 ECS SpawnSystem 日志串起来。不要把“客户端看到了敌人”当成“客户端生成了权威敌人”；客户端只是根据快照创建表现实体。</div></section>

<section id="source"><h2>10. 完整源码：按执行顺序逐文件阅读</h2><p>每个折叠块都是当前工作区的完整源码，左侧数字是真实行号。建议顺序：服务端启动/实体/模拟 → 协议/广播 → 客户端 Handler/Manager/Bridge → ECS 敌人生命周期 → 插值 → 武器命中适配器 → 服务端命中 Handler → 本地波次兼容逻辑。</p>
$(Details 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' '服务端敌人定时器、每房间 Tick、生成、移动、分离和停止。' 'RunTick 的顺序为什么是移动、生成、广播？')
$(Details 'ECSSurvioursServer/Server/Hotfix/Room/C2G_StartRoomRequestHandler.cs' '房主开始后把房间推进到 Playing，并启动 EnemySimulationRunner。' '为什么开始 Handler 只启动模块，不直接创建客户端敌人？')
$(Details 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemyConstants.cs' '服务端频率、速度、保持距离、碰撞近似、HP 和波次规则。' '哪些参数只能由服务端决定？')
$(Details 'ECSSurvioursServer/Server/Entity/Enemy/Enemy.cs' '服务端 Enemy Entity 和 EnemyTypes。' '它和 Unity.Entities.Entity 的区别是什么？')
$(Details 'ECSSurvioursServer/Server/Entity/Enemy/EnemySimulationState.cs' '服务端 Scene 级 Enemy Tick 状态。' '为什么 Timer 属于 Scene 而不是某个客户端？')
$(Details 'ECSSurvioursServer/Server/Entity/Room/Room.cs' '房间保存成员、敌人字典和每房间波次计时。' '多个房间如何隔离敌人？')
$(Details 'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs' '服务端玩家位置，敌人追踪目标从这里读取。' '敌人为什么不读取客户端 Transform？')
$(Details 'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySnapshotBroadcastHelper.cs' 'Enemy Entity 到 G2C_EnemySnapshotMessage 的复制。' '完整快照如何表达死亡？')
$(Details 'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' '服务端验证命中、扣血、去重和死亡移除。' '客户端只传 EnemyId 时服务端如何判定是否有效？')
$(Details 'ECSSurvioursServer/Server/Hotfix/PlayerInput/C2G_PlayerInputMessageHandler.cs' '服务端保存玩家输入意图，供敌人追踪的权威位置链路使用。' '敌人读取的位置是在哪个固定 Tick 更新的？')
$(Details 'ECSSurvioursServer/Server/Hotfix/Movement/PlayerMovementSimulationRunner.cs' '服务端玩家位置固定 Tick 模拟。' '为什么敌人和玩家必须共享服务端权威位置？')
$(Details 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' '敌人快照和命中意图的数据契约。' '哪些字段是快照，哪个消息只是攻击意图？')
$(Details 'Assets/Scripts/FantasyNetScripts/Enemy/G2C_EnemySnapshotMessageHandler.cs' '客户端接收快照并交给 NetworkManager。' '为什么 Handler 不直接创建 ECS Entity？')
$(Details 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' '客户端保存纯值敌人快照和 EnemyServerTick。' '为什么要拒绝旧 Tick？')
$(Details 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' '把网络 C# 快照复制成 ECS 组件和 Buffer。' '为什么网络层和 ECS 之间需要两次复制？')
$(Details 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyComponents.cs' 'ECS 网络敌人组件、身份、HP 和插值状态。' 'NetworkEnemyTag、NetworkEnemyIdentity、NetworkEnemyHealth 分别做什么？')
$(Details 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySnapshot.cs' '客户端网络层的纯值快照对象。' '为什么不保存协议消息本身？')
$(Details 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyPresentationConstants.cs' '服务端脚底坐标到客户端模型中心坐标的转换。' '为什么显示 Y 要抬高但协议位置不修改？')
$(Details 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' '客户端远端敌人的验证、创建、更新、清理、物理和插值目标。' '完整快照中消失的 EnemyId 如何让实体被销毁？')
$(Details 'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyPositionSyncSystem.cs' '每个 ECS 帧执行位置/旋转 Lerp/Slerp。' '它为什么不负责生成实体？')
$(Details 'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitIntent.cs' '本地 ECS 武器写入的 EnemyId Buffer。' '为什么不保存伤害值？')
$(Details 'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs' '主线程读取命中意图并调用 Fantasy Session。' '为什么 Job 不能直接调用 Session？')
$(Details 'Assets/Scripts/Weapon/CircleBulletWeapon.cs' '环绕武器在 TriggerEvent 中区分单机敌人和网络敌人。' '网络敌人命中和单机 DamageThisFrame 分支在哪里？')
$(Details 'Assets/Scripts/Weapon/AreaBulletWeapon.cs' '范围武器的网络命中意图分支。' '范围武器如何允许一个 Tick 命中多个 EnemyId？')
$(Details 'Assets/Scripts/Authoring/BulletAuthoring/StraightBulletAuthoring.cs' '直线子弹命中网络敌人的意图写入。' '直线子弹为什么也不直接扣网络敌人 HP？')
$(Details 'Assets/Scripts/EnemyWave/EnemyWaveAuthoring.cs' '本地波次 SO 烘焙和 EnemyType 到 ECS 预制体注册表。' '客户端波次配置和服务端波次规则的职责差异是什么？')
$(Details 'Assets/Scripts/EnemyWave/EnemyWaveComponents.cs' '波次 Buffer 与网络敌人预制体注册数据。' '注册表为什么只保存类型和 Prefab？')
$(Details 'Assets/Scripts/EnemyWave/EnemyWaveSystem.cs' '单机波次系统；联机时因网络身份有效而退出。' '如何保证接入网络后单机仍不受影响？')
$(Details 'Assets/Scripts/Authoring/EnemyAuthoring/EnemyAuthoring.cs' '敌人预制体 ECS Baker 和本地敌人组件。' '为什么远端生成后要移除 EnemyTag/AI 组件？')
$(Details 'Assets/Scripts/Authoring/EnemyAuthoring/EnemySpawnerAuthoring.cs' '旧客户端固定刷怪器的单机/联机分支。' '联机时哪个条件阻止重复刷怪？')
</section>

<div class="footer">生成时间：$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')。本文件由 Doc/GenerateNetworkEnemyGuide.ps1 生成；源码以工作区当前版本为准。</div></main></body></html>
"@

[System.IO.File]::WriteAllText($output, $html, [System.Text.UTF8Encoding]::new($false))
Write-Output "Generated $output"
