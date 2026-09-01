# Requires PowerShell 7. Run with:
# pwsh -NoProfile -File Doc/GenerateNetworkWeaponSyncGuide.ps1
$ErrorActionPreference = 'Stop'

# 生成网络武器表现同步的交互式逐步教程。
# 所有代码片段和完整源码都从当前工作区读取，避免教程与代码版本脱节。
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $PSScriptRoot 'NetworkWeaponSyncGuide.html'

function Encode([string]$value) { [System.Net.WebUtility]::HtmlEncode($value) }
function Slug([string]$path) {
    $value = $path -replace '[^A-Za-z0-9]+', '-'
    $value.Trim('-').ToLowerInvariant()
}
function ReadSource([string]$path) {
    $full = Join-Path $root ($path -replace '/', '\')
    if (-not (Test-Path -LiteralPath $full)) { throw "Missing source file: $path" }
    @(Get-Content -LiteralPath $full)
}
function CodeBlock([string]$path, [int]$start, [int]$end, [int[]]$highlight) {
    $source = ReadSource $path
    $start = [Math]::Max(1, $start)
    $end = [Math]::Min($source.Count, $end)
    $builder = [System.Text.StringBuilder]::new()
    for ($index = $start; $index -le $end; $index++) {
        $class = if ($highlight -contains $index) { 'code-line hot' } else { 'code-line' }
        $null = $builder.Append('<span class="' + $class + '"><span class="line-no">' +
            $index + '</span><span class="line-text">' + (Encode $source[$index - 1]) +
            "</span></span>`n")
    }
    '<pre class="code"><code>' + $builder.ToString() + '</code></pre>'
}
function FullCode([string]$path) {
    $source = ReadSource $path
    $id = Slug $path
    $builder = [System.Text.StringBuilder]::new()
    for ($index = 0; $index -lt $source.Count; $index++) {
        $number = $index + 1
        $null = $builder.Append('<span class="code-line" id="' + $id + '-line-' + $number + '"><span class="line-no">' +
            $number + '</span><span class="line-text">' + (Encode $source[$index]) +
            "</span></span>`n")
    }
    '<pre class="code full-code"><code>' + $builder.ToString() + '</code></pre>'
}

$stepDefinitions = [System.Collections.Generic.List[object]]::new()
function Step(
    [string]$title, [string]$actor, [string]$question, [string]$explanation,
    [string]$why, [string]$warning, [string]$path, [int]$start, [int]$end, [int[]]$highlight) {
    $index = $stepDefinitions.Count
    $stepDefinitions.Add([pscustomobject]@{Index=$index;Title=$title;Actor=$actor})
    $code = CodeBlock $path $start $end $highlight
    $safeTitle = Encode $title
    $safeActor = Encode $actor
    $safeQuestion = Encode $question
    $safeWhy = Encode $why
    $safeWarning = Encode $warning
    $stepNumber = $index + 1
    @"
<article class="flow-step" id="step-$index" data-index="$index">
  <div class="step-heading"><span class="step-number">$stepNumber</span><div><h2>$safeTitle</h2><span class="actor">$safeActor</span></div></div>
  <div class="step-grid">
    <div class="lesson">
      <div class="label">现在发生什么</div><p>$explanation</p>
      <div class="label">为什么这样设计</div><p>$safeWhy</p>
      <div class="question"><b>停下来想一想：</b>$safeQuestion</div>
      <div class="caution"><b>本步骤边界：</b>$safeWarning</div>
      <button class="done-button" onclick="markDone($index)">标记本步骤已理解</button>
    </div>
    <div class="code-panel">
      <div class="code-title"><span>当前执行代码</span><a href="#$(Slug $path)-line-$start">$path  L$start-$end</a></div>
      $code
    </div>
  </div>
</article>
"@
}

$stepsHtml = @()
$stepsHtml += Step `
    '先建立总地图：我们同步的不是武器实体' '学习目标 / 客户端 + 服务端' `
    '如果两个客户端的武器 Prefab 不一样，服务端应该发送哪个对象？' `
    '整条链路分成两条：选择结果链负责同步 WeaponId；直线武器开火链负责同步一次发射事件。服务端不会发送 Unity Prefab、ScriptableObject 或 ECS Entity。每个客户端拿到同一个 WeaponId 后，用自己的本地烘焙数据重新找到 Prefab。' `
    '稳定 ID 是跨客户端、跨资源版本都能理解的协议数据；资源本身属于客户端表现层。这样服务端不需要认识 Unity，也不会把客户端对象引用传过网络。' `
    '本页重点是远端表现，不是让远端显示实体在本地重复造成伤害。' `
    'Assets/Scripts/FantasyNetScripts/NetworkConnectionState.cs' 84 151 @(89,118,134)

$stepsHtml += Step `
    '第 1 步：SO 和 Prefab 先被烘焙成 PlayerWeaponOption' '客户端 ECS Baker' `
    '为什么运行时显示系统不能直接读取 WeaponDefinitionSO？' `
    '进入游戏 SubScene 时，PlayerSpawnAuthoring 的 Baker 把可选武器卡转换成 ECS Buffer。每条 PlayerWeaponOption 都包含 WeaponId、武器类型、BulletPrefab、AttackRange、OrbitDistance 等纯数据。后面的网络系统只查这个 Buffer，不在运行时访问 SO。' `
    'ECS/Burst 逻辑需要 unmanaged 数据；稳定 ID 用 FixedString 保存，Prefab 则是本客户端已经烘焙的 Entity 引用。网络只传 ID，客户端本地负责 ID 到资源的映射。' `
    '这里还没有网络通信，也还没有创建远端武器，只是在准备客户端资源索引。' `
    'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 60 85 @(72,74,75,76,84)

$stepsHtml += Step `
    '第 2 步：本地直线武器真的开火，并把意图写入 Buffer' '客户端本地 StraightBulletWeaponSystem' `
    '为什么本地子弹可以立即出现，而远端子弹要等网络？' `
    '本地系统先找目标、计算方向，然后通过 ECB 创建本地子弹。这是玩家自己看到的即时表现。同时，它把 WeaponId 和方向追加到本地玩家的 NetworkWeaponFireIntent Buffer。这个 Buffer 是 ECS 和网络发送器之间的暂存区。' `
    '本地玩家不能等服务器回包才看到自己的子弹，否则输入延迟会非常明显。网络层只额外记录一次“我刚刚按规则发射了什么”，不改变原来的本地武器逻辑。' `
    '此时只是意图，服务端还没有确认；客户端不能把这一步当成权威结果。' `
    'Assets/Scripts/Weapon/StraightBulletWeapon.cs' 41 115 @(82,87,93,100,104,105,107,113)

$stepsHtml += Step `
    '第 3 步：主线程发送器读取 Buffer，调用 Fantasy Session' '客户端 Fantasy 适配器' `
    '为什么 StraightBulletWeaponSystem 不直接调用 Session？' `
    'NetworkWeaponFireSender 是 MonoBehaviour，运行在主线程。它找到唯一的本地玩家，读取 NetworkWeaponFireIntent，检查网络连接、RoomPlayerId 和 Playing 状态，然后调用生成的 Session.C2G_WeaponFireMessage。发送后清空 Buffer，避免下一帧重复发送。' `
    'ECS Job/System 专心处理游戏数据，Fantasy Session 属于托管网络对象。把两者隔开可以避免 Job 直接访问 Session，也能让单机模式没有连接时安全退出。' `
    '发送器只负责传输，不负责创建子弹、不负责验证目标、不负责扣血。' `
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkWeaponFireSender.cs' 16 51 @(18,24,30,44,50)

$stepsHtml += Step `
    '第 4 步：协议定义一次客户端请求和一次服务端广播' '协议层 / Proto' `
    'C2G 和 G2C 两条消息分别解决什么问题？' `
    'C2G_WeaponFireMessage 是客户端报告“我想发射 WeaponId，方向是 X/Z”。G2C_WeaponFireMessage 是服务端确认后广播“哪个 RoomPlayerId 在哪里，以什么方向发射了哪把武器”。协议传的是纯值，不传 Entity、Prefab 或 Session。' `
    '客户端输入是可伪造的，所以 C2G 只能算意图；服务端广播的 Position 和方向才是其他客户端生成视觉子弹的依据。' `
    '修改 proto 后必须运行 Fantasy 协议导出器；OuterMessage.cs 等生成文件不能手改。' `
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 226 252 @(228,238,243,244,245,249)

$stepsHtml += Step `
    '第 5 步：服务端从 Session 反查玩家并验证开火' '服务端 C2G_WeaponFireMessageHandler' `
    '服务端为什么不相信客户端传来的 WeaponId、位置和频率？' `
    '服务端通过当前 Session 找到 RoomPlayer，确认房间处于 Playing，确认服务端保存的 WeaponId 和客户端提交的 WeaponId 都是直线武器；再限制同一服务端 Tick 最多接受一次开火。方向会重新归一化，非法或零方向直接丢弃。' `
    '客户端可以修改网络包，所以服务端必须重新验证身份、房间阶段、武器类型、频率和数值。服务端不接收客户端位置，而是使用自己模拟的玩家位置。' `
    '这个 Handler 只确认开火事件，不在这里创建 Unity 子弹，也不把服务端 Entity 发给客户端。' `
    'ECSSurvioursServer/Server/Hotfix/Combat/C2G_WeaponFireMessageHandler.cs' 14 63 @(16,24,25,26,34,41,44,50,54,55,62)

$stepsHtml += Step `
    '第 6 步：服务端用权威位置广播给房间所有人' '服务端 WeaponFireBroadcastHelper' `
    '为什么广播位置来自 player.Position，而不是消息里的位置？' `
    '服务端遍历房间成员，为每个有效 Session 创建一份 G2C_WeaponFireMessage。消息中的 RoomId、RoomPlayerId、WeaponId、Position 和 Direction 都由服务端填写，然后发送并 Dispose 对象池消息。' `
    '服务端位置是其他客户端生成子弹时的出生点；如果使用客户端上传的位置，恶意客户端就能让远端子弹从任意位置出现。每个 Session 使用独立消息对象，符合 Fantasy 对象池生命周期。' `
    '广播的是一次视觉事件，不是把一颗服务端子弹实体复制给客户端。' `
    'ECSSurvioursServer/Server/Hotfix/Combat/WeaponFireBroadcastHelper.cs' 11 44 @(18,26,29,30,31,32,33,34,38,42)

$stepsHtml += Step `
    '第 7 步：客户端过滤旧连接和自己的广播' '客户端 G2C_WeaponFireMessageHandler' `
    '为什么发射者自己不能再生成一次远端子弹？' `
    '客户端收到广播后，先确认当前 Fantasy Session 仍然是这条消息所属的连接，并确认 RoomId 没过期。发射者自己的本地子弹已经在第 2 步创建，所以丢弃自己的广播；其他玩家的事件才交给 NetworkManager 保存。' `
    '服务端会把事件广播给房间所有人，包括发射者。过滤自己的事件可以避免本地出现两颗重叠子弹，也避免延迟回包覆盖即时本地表现。' `
    'Handler 只复制纯值，不直接访问 ECS Entity；网络回调和 ECS 主线程通过 NetworkManager 解耦。' `
    'Assets/Scripts/FantasyNetScripts/Combat/G2C_WeaponFireMessageHandler.cs' 13 34 @(15,17,18,24,27,32)

$stepsHtml += Step `
    '第 8 步：NetworkManager 把对象池消息变成一次性纯值快照' '客户端 NetworkManager' `
    '为什么不能把 G2C_WeaponFireMessage 本身存起来？' `
    'AddWeaponFire 只提取 RoomPlayerId、WeaponId、位置和方向，构造 NetworkWeaponFireSnapshot 放入列表。Bridge 下一次 Update 调用 CopyWeaponFires，把列表复制到自己的临时列表，然后清空 NetworkManager 队列。' `
    'Fantasy 消息来自对象池，Handler 返回后消息生命周期由框架管理；把它变成普通 C# 纯值，才能安全跨越网络回调、场景切换和 ECS 主线程。开火事件是一次性队列，不能像位置快照一样只保留最后一份。' `
    '列表清空表示“已交给下一层”，不表示子弹已经命中敌人；命中销毁由后面的 ECS 系统处理。' `
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 205 247 @(209,214,221,222,223,229,231,239)

$stepsHtml += Step `
    '第 9 步：Bridge 把网络纯值复制到 ECS Buffer' '客户端 FantasyNetworkEcsBridge' `
    '为什么还要从 C# 列表复制一次到 ECS？' `
    'Bridge 维护一个网络状态 ECS 实体。它把 NetworkManager 的房间成员复制到 NetworkRoomMember Buffer，把待处理开火事件复制到 NetworkRemoteWeaponFire Buffer。WeaponId 转成 FixedString64Bytes，位置转成 float3，方向转成 float2。' `
    '网络层可以使用 Session、List 和托管 string；ECS 系统和 Job 需要纯值组件和 Buffer。Bridge 是两种运行时世界之间的边界，后面的 ECS 系统不再接触 Fantasy Session。' `
    '开火事件追加进 Buffer，不能每帧只保留最后一个；换房时才清掉旧房间 Buffer，防止上一局的子弹事件进入新房间。' `
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 259 284 @(261,266,267,269,273,274,275,277,280,281,282)

$stepsHtml += Step `
    '第 10 步：远端玩家实体先记录 WeaponId，但不立即攻击' '客户端 NetworkRemotePlayerSpawnSystem' `
    '远端玩家生成和远端武器生成为什么拆成两个系统？' `
    '远端玩家生成系统根据 NetworkRoomMember 创建角色根实体，移除 PlayerTag，添加 RemotePlayerTag、NetworkRoomPlayer 和 NetworkRemoteWeaponDisplay。WeaponEntity 先是 Entity.Null，NetworkRemoteWeaponDisplaySystem 会在资源和成员 Buffer 准备好后再创建表现。' `
    '玩家实体生命周期和武器表现生命周期是两个职责。拆开后，角色加载慢、武器配置尚未准备或武器发生替换，都可以独立重试；更重要的是远端玩家不会拥有本地 PlayerTag，不会启动本地攻击逻辑。' `
    'NetworkRemoteWeaponDisplay 中保存的只是状态和本地显示实体引用，不是网络实体引用。' `
    'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 126 148 @(126,130,131,134,140,142,147)

$stepsHtml += Step `
    '第 11 步：显示系统按 WeaponId 找到本地 PlayerWeaponOption' '客户端 NetworkRemoteWeaponDisplaySystem' `
    '系统如何把字符串 WeaponId 变成真正的 ECS Prefab？' `
    '系统先确认房间状态、NetworkRoomMember Buffer 和 PlayerWeaponOption Buffer 都有效。然后查询远端玩家，按 RoomPlayerId 找到成员的 WeaponId，再按 WeaponId 找到本地 PlayerWeaponOption。找到合法 BulletPrefab 后，才进入待创建列表。' `
    '服务端只负责确认 ID；客户端自己的 PlayerSpawnAuthoring Baker 负责把 ID 和本地 Prefab 建立映射。两个客户端即使资源文件不同，只要稳定 ID 相同，就能各自显示对应资源。' `
    '查询阶段只收集 PendingDisplay，不能在 SystemAPI.Query 遍历过程中直接 Instantiate；结构变化会使查询迭代器失效。' `
    'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 39 103 @(45,52,58,63,68,69,70,89,101)

$stepsHtml += Step `
    '第 12 步：三种武器共用“纯显示实体”原则' '客户端显示实体配置' `
    '为什么远端显示实体要移除攻击和物理组件？' `
    '实体实例化后，显示系统集中移除 StraightBulletData、AreaBulletData、CircleBulletData、CircleBulletOrbit、DestroyEntityFlag 以及物理组件。实体只留下模型和 Transform 相关数据，远端视觉不会进入本地伤害链。' `
    '如果直接复用本地攻击实体，远端玩家的武器会在每个客户端各自索敌、碰撞和扣血，产生重复伤害。网络表现和权威战斗必须分离。' `
    '直线武器的攻击子弹不是常驻挂件；这里不会创建停在玩家面前的假子弹，真正的远端子弹要等第 15 步的开火事件。' `
    'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 224 282 @(232,233,234,235,236,237,238,239,241,260,266,277,279,281)

$stepsHtml += Step `
    '第 13 步：环绕武器创建多个实体，并由网络系统独立旋转' '客户端 NetworkRemoteCircleWeaponDisplaySystem' `
    '为什么环绕武器不能复用本地 CircleBulletOrbitSystem？' `
    '环绕武器按照 OrbitCount 创建多个显示实体。每个实体保存 Owner、RotationSpeed、OrbitDistance 和 Angle；网络专用系统每帧读取远端玩家位置，更新角度、世界位置和自身旋转。' `
    '本地 CircleBulletOrbitSystem 依赖本地 CircleBulletWeapon 组件，而远端玩家为了不攻击并没有这个组件。单独的网络显示状态既保留视觉效果，又不会误启用本地攻击。' `
    '环绕实体使用世界坐标更新，所以不再同时挂 Parent；否则世界坐标和父子层级会叠加，造成偏移。' `
    'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 439 493 @(444,446,464,467,477,485,486,490)

$stepsHtml += Step `
    '第 14 步：领域武器用 Parent、位置和 AttackRange 表现' '客户端领域显示配置' `
    '为什么领域武器需要单独设置 Scale？' `
    '单机 AreaBulletWeaponSystem 用玩家位置下移 0.5，并把 AttackRange 写入 LocalTransform.Scale。远端显示也按同样的本地偏移和服务端确认的 PlayerWeaponOption.AttackRange 设置；Parent 让领域跟随远端玩家移动。' `
    '领域预制体的视觉大小来自攻击范围。只实例化 Prefab 而保持默认 Scale=1，会导致远端看到一个很小的圆；位置不一致还会让圆心埋入地面。' `
    '远端领域只是显示，不执行本地 AreaBulletWeaponSystem 的攻击范围检测。' `
    'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 252 282 @(254,257,277,278,279,281)

$stepsHtml += Step `
    '第 15 步：远端直线开火事件安全地生成一枚视觉子弹' '客户端 NetworkRemoteWeaponFireDisplaySystem' `
    '为什么这里必须先复制/清空 Buffer，再 Instantiate？' `
    '系统先把 NetworkRemoteWeaponFire 和 PlayerWeaponOption 复制到 NativeList，并清空原事件 Buffer。之后才实例化远端子弹、修改组件。武器配置暂时找不到时，事件放入 pending；结构变化完成后重新取得 Buffer，再写回 pending。' `
    'EntityManager.Instantiate、AddComponent、RemoveComponent 都可能改变 ECS 结构。继续使用结构变化前取得的 DynamicBuffer 会让 BufferTypeHandle 失效，导致异常和同一事件重复生成。' `
    '这个系统只处理 Straight 类型；Area/Circle 的常驻显示已经在第 12-14 步完成。' `
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkWeaponFire.cs' 113 172 @(116,124,126,130,135,143,146,160,164,167,168,170)

$stepsHtml += Step `
    '第 16 步：远端直线子弹移动、碰敌销毁、5 秒兜底' '客户端远端子弹生命周期' `
    '远端子弹既不能重复伤害，又为什么还要检测敌人？' `
    'ConfigureBullet 移除碰撞和攻击组件，只保留 StraightBulletData 让 MoveBulletSystem 推进位置，并添加 NetworkRemoteStraightBullet 生命周期。网络命中检测系统使用 OverlapSphere 查询附近 EnemyTag/NetworkEnemyTag，命中时只销毁视觉子弹；没有敌人时由 5 秒生命周期系统兜底销毁。' `
    '远端子弹是表现，不是权威攻击实体。它需要像本地子弹一样在画面上碰到敌人后消失，但不能进入本地 BulletAttackSystem，否则同一攻击会在多个客户端重复扣血。' `
    '远端视觉命中不会写 DamageThisFrame，也不会发送 NetworkEnemyHitIntent；真正伤害仍由服务端命中链路决定。' `
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkWeaponFire.cs' 175 216 @(181,183,188,189,193,197,212,214)

$stepsHtml += Step `
    '第 17 步：远端武器如何跟随、替换和断线清理' '客户端 ECS 生命周期' `
    '为什么武器显示实体不能脱离远端玩家单独存在？' `
    '创建的领域/环绕显示实体会加入远端玩家的 LinkedEntityGroup。武器改变时，显示系统先清理旧实体再创建新实体；远端玩家离开成员快照时，玩家根实体和 LinkedEntityGroup 一起销毁，武器不会残留在场景里。' `
    '武器是玩家表现的一部分，生命周期必须绑定玩家。LinkedEntityGroup 同时解决断线、换房和武器替换的清理问题。' `
    'NetworkRemoteWeaponDisplayEntity Buffer 和 WeaponEntity 同时保留是为了兼容多实体环绕武器及旧状态，不要把它们误认为网络传输字段。' `
    'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 179 218 @(182,185,202,210,214,216)

$stepsHtml += Step `
    '第 18 步：把一发直线子弹完整串起来' '全流程回放' `
    '现在请你自己说出这颗远端子弹经历了哪些层？' `
    '完整顺序是：本地 StraightBulletWeaponSystem 创建本地子弹并写 Intent；Sender 调用 C2G；服务端 Handler 验证；BroadcastHelper 用服务端位置发 G2C；接收端过滤自己并进入 NetworkManager 队列；Bridge 复制到 ECS Buffer；FireDisplaySystem 生成无碰撞视觉子弹；MoveBulletSystem 推进；HitSystem 只销毁视觉；LifetimeSystem 兜底。' `
    '每一层只做一件事：本地玩法负责即时反馈，Session 负责传输，服务端负责权威确认，NetworkManager/Bridge 负责边界转换，ECS 负责本地显示生命周期。职责越清楚，越不容易把“显示”误写成“伤害”。' `
    '如果只看到本地子弹，检查发送和服务端广播；如果看到红色激光，检查事件是否被消费；如果远端武器很小，检查 AttackRange Scale；如果远端子弹穿透，检查 HitSystem 和 PhysicsWorld。' `
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkWeaponFire.cs' 100 172 @(106,113,124,126,130,135,160,164,167)

$sourceFiles = @(
    'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs',
    'Assets/Scripts/Weapon/StraightBulletWeapon.cs',
    'Assets/Scripts/Weapon/AreaBulletWeapon.cs',
    'Assets/Scripts/Weapon/CircleBulletWeapon.cs',
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkWeaponFire.cs',
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkWeaponFireSender.cs',
    'Assets/Scripts/FantasyNetScripts/Combat/G2C_WeaponFireMessageHandler.cs',
    'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs',
    'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs',
    'Assets/Scripts/FantasyNetScripts/NetworkConnectionState.cs',
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto',
    'ECSSurvioursServer/Server/Hotfix/Combat/C2G_WeaponFireMessageHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/Combat/WeaponFireBroadcastHelper.cs',
    'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs'
)

$fullSourceHtml = @()
foreach ($sourceFile in $sourceFiles) {
    $fullSourceHtml += '<details class="source-file"><summary>' + (Encode $sourceFile) + '</summary>' +
        '<p class="source-intro">完整源码。步骤右侧的代码片段来自同一文件，行号与此处一致。</p>' +
        (FullCode $sourceFile) + '</details>'
}

$sideNav = @()
foreach ($definition in $stepDefinitions) {
    $sideNav += '<button class="step-link" id="step-link-' + $definition.Index +
        '" onclick="showStep(' + $definition.Index + ')"><span>' + ($definition.Index + 1) +
        '</span>' + (Encode $definition.Title) + '</button>'
}

$css = @'
:root{--bg:#0f1720;--panel:#182331;--panel-2:#202f40;--panel-3:#111a24;--ink:#eef4fa;--muted:#a9b8c8;--line:#35485b;--cyan:#79dcff;--green:#8be4ad;--amber:#ffd37a;--pink:#ff9eb9;--code:#0a1017;--shadow:0 12px 35px #05090e66}*{box-sizing:border-box}html{scroll-behavior:smooth}body{margin:0;background:#0b1118;color:var(--ink);font:15px/1.75 system-ui,-apple-system,"Segoe UI","Microsoft YaHei",sans-serif}button{font:inherit}a{color:var(--cyan)}.app{display:grid;grid-template-columns:285px minmax(0,1fr);min-height:100vh}.rail{position:sticky;top:0;height:100vh;overflow:auto;padding:22px 14px;background:#0b131ce8;border-right:1px solid var(--line);backdrop-filter:blur(12px)}.rail-title{font-weight:800;color:#fff;font-size:17px;margin:0 8px 8px}.rail-sub{font-size:12px;color:var(--muted);margin:0 8px 18px}.step-link{display:flex;width:100%;gap:9px;align-items:flex-start;text-align:left;color:var(--muted);background:transparent;border:0;border-left:3px solid transparent;padding:8px 8px;margin:2px 0;cursor:pointer;border-radius:0 6px 6px 0}.step-link span{color:#6f8295;min-width:22px}.step-link:hover{background:#172534;color:var(--ink)}.step-link.active{background:#203345;color:#fff;border-left-color:var(--cyan)}.step-link.done{color:var(--green)}.step-link.done span:after{content:" ✓"}.content{min-width:0;padding:32px clamp(18px,4vw,58px) 70px;max-width:1500px}.hero{max-width:1050px}.eyebrow{letter-spacing:.08em;color:var(--amber);font-size:12px;font-weight:800}.hero h1{font-size:clamp(30px,4vw,52px);line-height:1.15;margin:8px 0 15px}.hero p{font-size:18px;color:var(--muted);max-width:980px}.callout{background:#172b32;border:1px solid #3e7c79;border-radius:10px;padding:14px 16px;margin:18px 0;box-shadow:var(--shadow)}.callout b{color:var(--green)}.topbar{position:sticky;top:0;z-index:4;display:flex;align-items:center;gap:12px;flex-wrap:wrap;background:#0f1720e8;backdrop-filter:blur(12px);border-bottom:1px solid var(--line);padding:10px 0;margin:0 0 24px}.progress{height:7px;flex:1;min-width:150px;background:#233443;border-radius:20px;overflow:hidden}.progress i{display:block;height:100%;width:0;background:var(--cyan);transition:width .25s}.progress-text{font-size:13px;color:var(--muted);white-space:nowrap}.nav-button,.done-button{border:1px solid #4c667d;border-radius:6px;background:#1c3042;color:var(--ink);padding:7px 11px;cursor:pointer}.nav-button:hover,.done-button:hover{background:#29475d}.nav-button:disabled{opacity:.4;cursor:not-allowed}.flow-step{display:none;scroll-margin-top:80px}.flow-step.active{display:block}.step-heading{display:flex;gap:14px;align-items:flex-start;border-bottom:1px solid var(--line);padding-bottom:13px;margin-bottom:17px}.step-number{display:grid;place-items:center;width:40px;height:40px;border-radius:50%;background:var(--cyan);color:#09202c;font-size:20px;font-weight:900;flex:none}.step-heading h2{font-size:clamp(22px,3vw,34px);line-height:1.2;margin:0 0 4px}.actor{color:var(--amber);font-size:13px}.step-grid{display:grid;grid-template-columns:minmax(270px,.72fr) minmax(430px,1.28fr);gap:18px;align-items:start}.lesson,.code-panel{background:var(--panel);border:1px solid var(--line);border-radius:10px;box-shadow:var(--shadow)}.lesson{padding:18px}.label{font-size:12px;font-weight:800;letter-spacing:.05em;color:var(--green);text-transform:uppercase;margin-top:3px}.lesson p{color:var(--muted);margin:6px 0 17px}.question{background:#2a2418;border-left:3px solid var(--amber);padding:10px 12px;color:#f2dfad;margin:14px 0}.question b{color:var(--amber)}.caution{background:#2c2025;border-left:3px solid var(--pink);padding:10px 12px;color:#e8bdc9;margin:14px 0}.caution b{color:var(--pink)}.done-button{margin-top:8px;color:var(--green)}.code-panel{min-width:0;overflow:hidden}.code-title{display:flex;justify-content:space-between;gap:12px;align-items:center;padding:11px 13px;color:var(--cyan);font-weight:700;border-bottom:1px solid var(--line);font-size:13px}.code-title a{font-weight:400;white-space:nowrap}.code{margin:0;padding:10px 0;max-height:540px;overflow:auto;background:var(--code);font:12px/1.55 ui-monospace,SFMono-Regular,Consolas,"Cascadia Code",monospace}.code-line{display:block;min-width:max-content;padding-right:20px}.code-line.hot{background:#3b351d;box-shadow:inset 4px 0 var(--amber)}.line-no{display:inline-block;width:48px;text-align:right;padding-right:12px;margin-right:12px;color:#5f748a;border-right:1px solid #1c2a38;user-select:none}.line-text{color:#d9e3ed}.model{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:18px 0}.model div{background:var(--panel);border:1px solid var(--line);padding:11px;border-radius:8px}.model b{display:block;color:var(--green)}.model span{color:var(--muted);font-size:13px}.source-wrap{margin-top:34px;border-top:1px solid var(--line);padding-top:22px}.source-wrap h2{font-size:27px}.source-file{background:var(--panel-3);border:1px solid var(--line);border-radius:8px;margin:10px 0;scroll-margin-top:80px}.source-file summary{cursor:pointer;padding:11px 14px;color:var(--cyan);font-weight:700}.source-intro{color:var(--muted);font-size:13px;padding:0 14px}.full-code{max-height:680px;border-top:1px solid var(--line)}.footer{color:var(--muted);border-top:1px solid var(--line);margin-top:35px;padding-top:16px;font-size:13px}@media(max-width:1000px){.app{grid-template-columns:1fr}.rail{position:relative;height:auto;max-height:250px;border-right:0;border-bottom:1px solid var(--line)}.step-link{display:none}.step-link.active,.step-link.done{display:flex}.step-grid{grid-template-columns:1fr}.code-panel{order:2}.model{grid-template-columns:repeat(2,1fr)}}@media(max-width:560px){.content{padding:22px 12px 50px}.hero h1{font-size:31px}.hero p{font-size:16px}.code-title{align-items:flex-start;flex-direction:column}.model{grid-template-columns:1fr}}
'@

$template = @'
<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>网络武器表现同步 - 逐步执行教程</title><style>__CSS__</style></head><body>
<div class="app"><aside class="rail"><div class="rail-title">网络武器同步</div><p class="rail-sub">按步骤阅读。当前步骤只显示当前要执行的代码，底部保留全部源码。</p><div id="step-nav">__NAV__</div></aside>
<main class="content"><header class="hero"><div class="eyebrow">ECSSURVIVOURS / FANTASYNET / UNITY ECS</div><h1>网络武器表现同步：一颗子弹如何从本地开火走到远端画面</h1><p>这是面向网络游戏初学者的逐步执行版教程。点击下一阶段，先读左边发生了什么，再看右边真实代码，最后回答问题并标记理解。</p><div class="callout"><b>最重要的边界：</b>网络同步的是稳定的 <code>WeaponId</code> 和经过服务端确认的开火事件；客户端自己用本地烘焙资源创建显示实体。远端显示实体不会在本地重复造成伤害。</div></header>
<div class="model"><div><b>选择链</b><span>WeaponId 从 UI 到服务端房间状态</span></div><div><b>表现链</b><span>WeaponId 映射为 Area/Circle 显示实体</span></div><div><b>开火链</b><span>Straight 事件从 C2G 到 G2C</span></div><div><b>隔离链</b><span>显示、移动、命中销毁与伤害分开</span></div></div>
<div class="topbar"><button class="nav-button" id="prev" onclick="previousStep()">上一阶段</button><button class="nav-button" id="next" onclick="nextStep()">下一阶段</button><div class="progress"><i id="progress-bar"></i></div><span class="progress-text" id="progress-text"></span></div>
<section id="steps">__STEPS__</section>
<section class="source-wrap" id="all-source"><h2>最后：按执行顺序阅读完整源码</h2><p>上面的步骤代码是“放大镜”，这里是当前工作区对应文件的完整源码。建议先完成步骤，再展开源码；源码中的行号与当前文件一致。</p>__SOURCES__</section>
<div class="footer">生成时间：__TIME__。生成脚本：Doc/GenerateNetworkWeaponSyncGuide.ps1。协议或模块变更后请重新运行生成脚本。</div></main></div>
<script>
const steps=[...document.querySelectorAll('.flow-step')];let current=0;const doneKey='network-weapon-sync-guide-done';let done=JSON.parse(localStorage.getItem(doneKey)||'[]');
function showStep(index,scroll=true){if(!steps.length)return;current=Math.max(0,Math.min(index,steps.length-1));steps.forEach((s,i)=>s.classList.toggle('active',i===current));document.querySelectorAll('.step-link').forEach((b,i)=>b.classList.toggle('active',i===current));document.getElementById('prev').disabled=current===0;document.getElementById('next').disabled=current===steps.length-1;document.getElementById('progress-bar').style.width=((current+1)/steps.length*100)+'%';document.getElementById('progress-text').textContent='第 '+(current+1)+' / '+steps.length+' 步';if(scroll)document.getElementById('step-'+current).scrollIntoView({behavior:'smooth',block:'start'});}
function nextStep(){showStep(current+1)}function previousStep(){showStep(current-1)}function markDone(index){if(!done.includes(index))done.push(index);localStorage.setItem(doneKey,JSON.stringify(done));document.getElementById('step-link-'+index).classList.add('done');updateDoneButtons();}
function updateDoneButtons(){done.forEach(i=>{const b=document.querySelector('#step-'+i+' .done-button');if(b)b.textContent='已标记：我理解了';});}
document.addEventListener('keydown',e=>{if(e.key==='ArrowRight')nextStep();if(e.key==='ArrowLeft')previousStep();});done.forEach(i=>{const b=document.getElementById('step-link-'+i);if(b)b.classList.add('done');});updateDoneButtons();let hash=location.hash.match(/^#step-(\d+)$/);showStep(hash?Number(hash[1]):0,false);
</script></body></html>
'@

$navHtml = ($sideNav -join "`n")
$stepHtmlText = ($stepsHtml -join "`n")
$sourceHtmlText = ($fullSourceHtml -join "`n")
$html = $template.Replace('__CSS__', $css).Replace('__NAV__', $navHtml).Replace('__STEPS__', $stepHtmlText).Replace('__SOURCES__', $sourceHtmlText).Replace('__TIME__', (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
[System.IO.File]::WriteAllText($output, $html, [System.Text.UTF8Encoding]::new($false))
Write-Output "Generated $output with $($stepDefinitions.Count) steps and $($sourceFiles.Count) full source files"
