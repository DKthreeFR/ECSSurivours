# Requires PowerShell 7. Run with:
# pwsh -NoProfile -File Doc/GenerateNetworkCombatLifecycleGuide.ps1
$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $PSScriptRoot 'NetworkCombatLifecycleGuide.html'

function Encode([string]$value) { [System.Net.WebUtility]::HtmlEncode($value) }
function Slug([string]$path) { (($path -replace '[^A-Za-z0-9]+', '-').Trim('-')).ToLowerInvariant() }
function ReadSource([string]$path) {
    $full = Join-Path $root ($path -replace '/', '\')
    if (-not (Test-Path -LiteralPath $full)) { throw "Missing source file: $path" }
    @(Get-Content -LiteralPath $full)
}
function CodeBlock([string]$path, [int]$start, [int]$end, [int[]]$highlight) {
    $source = ReadSource $path
    $start = [Math]::Max(1, $start); $end = [Math]::Min($source.Count, $end)
    $builder = [System.Text.StringBuilder]::new()
    for ($i = $start; $i -le $end; $i++) {
        $class = if ($highlight -contains $i) { 'code-line hot' } else { 'code-line' }
        $null = $builder.Append('<span class="' + $class + '"><span class="line-no">' + $i +
            '</span><span class="line-text">' + (Encode $source[$i - 1]) + "</span></span>`n")
    }
    '<pre class="code"><code>' + $builder.ToString() + '</code></pre>'
}
function FullCode([string]$path) {
    $source = ReadSource $path; $id = Slug $path
    $builder = [System.Text.StringBuilder]::new()
    for ($i = 0; $i -lt $source.Count; $i++) {
        $n = $i + 1
        $null = $builder.Append('<span class="code-line" id="' + $id + '-line-' + $n + '"><span class="line-no">' +
            $n + '</span><span class="line-text">' + (Encode $source[$i]) + "</span></span>`n")
    }
    '<pre class="code full-code"><code>' + $builder.ToString() + '</code></pre>'
}

$steps = [System.Collections.Generic.List[object]]::new()
function AddStep([string]$title, [string]$actor, [string]$explanation, [string]$why,
    [string]$question, [string]$boundary, [string]$path, [int]$start, [int]$end, [int[]]$highlight) {
    $steps.Add([pscustomobject]@{
        Title=$title; Actor=$actor; Explanation=$explanation; Why=$why; Question=$question;
        Boundary=$boundary; Path=$path; Start=$start; End=$end; Highlight=$highlight
    })
}

AddStep '先看总地图：两条不同的网络链路' '学习目标' `
    '本教程同时追踪两条链路。链路 A 是玩家武器命中敌人：客户端只发送 EnemyId 和 WeaponId，服务端验证后扣血或删除敌人。链路 B 是敌人攻击玩家：服务端选择存活目标、扣除 RoomPlayer.CurrentHp、写入 IsDead，随后通过玩家快照让本地和远端表现一致。' `
    '网络游戏中最重要的边界是：客户端可以立即表现，但服务端保存最终结果。客户端的 ECS Entity、Prefab、SO 和本地 Transform 都不能直接当成权威数据传给服务器。' `
    '哪一边决定最终伤害数值？哪一边只负责把结果显示出来？' `
    '这里先建立概念，不代表某一行代码已经执行。后面的步骤会按实际调用顺序逐段展开。' `
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 164 240 @(164,175,197,228)

AddStep '第 1 步：本地武器检测到网络敌人' 'Unity ECS 武器系统' `
    '环绕、领域和直线武器仍然由客户端本地系统负责索敌、碰撞或生成子弹。检测到带 NetworkEnemyTag 的敌人时，不直接修改敌人的生命，而是把 EnemyId 和当前 WeaponId 写入本地玩家的 NetworkEnemyHitIntent Buffer。' `
    '本地玩家需要立即看到武器效果，所以检测和表现不能全部等待服务器；但生命值必须由服务器计算，避免每个客户端各自扣一次血。' `
    '为什么命中意图里没有 Damage 字段？如果客户端发送 Damage=9999，会有什么安全问题？' `
    '单机敌人仍走 DamageThisFrame；只有 NetworkEnemyTag 才进入网络意图分支，因此这条改动不会替换单机伤害链。' `
    'Assets/Scripts/Weapon/CircleBulletWeapon.cs' 285 352 @(307,328,334,338,349)

AddStep '第 2 步：ECS 命中意图 Buffer 是中转站' 'ECS 与网络的边界' `
    'NetworkEnemyHitIntent 是一个 DynamicBuffer 元素。NetworkEnemyHitIntentSetupSystem 发现本地玩家后补齐这个 Buffer。武器 ECS 系统写入它，MonoBehaviour 发送器稍后在主线程读取它。' `
    'ECS Job 不应该直接持有 Fantasy Session。Buffer 让高频游戏逻辑和托管网络对象解耦，也让单机没有网络时仍能安全运行。' `
    'Buffer 里存的是“要发送的意图”，还是服务器已经确认的结果？' `
    '发送器成功复制后会清空 Buffer；清空只代表已经交给网络层，不代表命中已经生效。' `
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitIntent.cs' 1 48 @(8,20,28,34,42)

AddStep '第 3 步：发送器调用生成的 Fantasy Session 方法' 'Unity 主线程网络适配器' `
    'NetworkEnemyHitSender 在 Update 中找到本地玩家，检查连接、房间、Playing 状态和死亡标记，然后去重 EnemyId，调用生成的 Session.C2G_EnemyHitMessage(enemyId, weaponId)。它不做目标选择、不扣血。' `
    'Fantasy Session 属于托管网络运行时，放在 MonoBehaviour 主线程处理最稳妥；ECS 系统只产生纯值，发送器负责把纯值转换为协议调用。' `
    '为什么发送前还要检查 CharacterDead？死亡快照和 Unity Update 可能落在同一帧，会不会有已经排队的旧命中？' `
    '这是单向 IMessage，不等待 response；命中结果要从后续敌人快照观察。' `
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs' 16 83 @(31,42,56,66,73,77)

AddStep '第 4 步：服务端 Handler 逐层验证命中' 'Fantasy 服务端 Combat Handler' `
    '服务端从 Session 反查 RoomPlayer，依次确认房间存在、处于 Playing、WeaponId 与服务端当前装备一致、武器伤害存在、EnemyId 属于当前房间、同 Tick 没有重复命中，并检查服务端保存的玩家/敌人距离。所有 rejected/ignored 分支都在扣血前 return。' `
    '客户端提交的数据都可能被修改。服务端必须自己查房间、玩家、武器、敌人和坐标，不能相信客户端上传的最终位置或伤害。' `
    '日志出现 Out of range 时，说明前面的 WeaponId 校验通常已经通过了吗？为什么？' `
    '当前 V1 的距离校验是合法性检查，不是客户端伤害计算；真正扣血语句必须位于所有拒绝分支之后。' `
    'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 14 112 @(24,35,48,58,73,84,91,97,105)

AddStep '第 5 步：合法命中扣血，敌人死亡就从权威集合删除' '服务端 Enemy 状态' `
    '验证通过后，服务端从 LoadoutCatalog 得到攻击伤害，修改 Enemy.CurrentHp。如果 HP 仍大于零，只记录命中；如果 HP 归零，就从 room.Enemies 删除并 Dispose Enemy Entity。下一份完整敌人快照不会再包含这个 EnemyId。' `
    '“删除”是服务端权威生命周期结束；客户端不会收到一个 Destroy 命令，而是通过下一份快照发现旧 ID 消失，再销毁自己的显示实体。' `
    '为什么客户端不能收到命中后直接把敌人销毁？如果服务端拒绝命中，客户端会发生什么？' `
    '客户端本地命中效果可以先播放，但敌人的最终 HP/存在性必须等待服务端快照。' `
    'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs' 84 112 @(91,97,103,108)

AddStep '第 6 步：敌人攻击模块只选择存活玩家' '服务端 EnemyAttackSimulation' `
    '每个固定 Tick，敌人调用 EnemyTargeting.TryFindNearestLivingPlayer。死亡玩家不会成为目标；近战和 Boss 接触攻击直接扣血，远程敌人/Boss 创建服务端 EnemyProjectile，之后由服务端模拟飞行并在命中时扣血。' `
    '目标选择、攻击距离、投射物速度和伤害必须在服务端统一，否则两个客户端可能看到不同的追踪目标或不同的受伤结果。' `
    '如果房间所有玩家都死亡，敌人应该继续追某个尸体吗？' `
    '客户端只负责敌人表现和受击显示，不会因为本地碰撞自行给联机玩家扣血。' `
    'ECSSurvioursServer/Server/Hotfix/Enemy/EnemyAttackSimulation.cs' 15 180 @(24,31,45,53,67,91,121,147,153,161)

AddStep '第 7 步：远程敌人子弹在客户端做插值' '客户端 Enemy 投射物显示系统' `
    '服务端按固定 Tick 广播投射物位置，客户端的渲染帧通常比服务端 Tick 更快。如果每帧直接把 Transform 设置成快照位置，子弹就会一 Tick 一跳。NetworkEnemyProjectileDisplay 保存 FromPosition、TargetPosition、Velocity 和 ElapsedSeconds，在两份快照之间用 math.lerp 平滑移动。' `
    '插值只改变远端视觉，不改变服务端命中结果。关键问题是同一份 ECS Buffer 会在多个渲染帧中被重复读到：如果每帧都把 ElapsedSeconds 清零，插值永远走不完。因此用 TargetServerTick 记录已经应用过的快照，同一 ServerTick 只重置一次；新快照到达时从当前 LocalTransform.Position 继续，避免从旧目标位置回跳。' `
    '为什么不能让每个客户端自己推断远程子弹是否命中？TargetServerTick 解决的是网络时序问题还是伤害权威问题？' `
    '远程投射物是纯显示实体：它移除了本地伤害、碰撞和单机生命周期组件。服务端仍负责生成、移动、命中和移除；客户端只负责创建 Prefab、插值和在快照消失后清理。' `
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyProjectileDisplaySystem.cs' 19 30 @(21,23,24,25,26,27,28)

AddStep '第 8 步：新快照只更新一次，显示位置连续过渡' 'NetworkEnemyProjectileDisplaySystem' `
    '系统先用 ProjectileId 找到已有显示实体。UpdateExisting 收到服务端 ServerTick 后，如果 TargetServerTick 已经大于等于该 Tick，就直接返回，避免同一快照每帧重置。发现新 Tick 时读取当前 LocalTransform.Position 作为 FromPosition，写入新的 TargetPosition 和 Velocity，并把经过时间清零；随后 NetworkEnemyProjectileInterpolationSystem 每个 ECS 帧推进 ElapsedSeconds，直到插值因子达到 1。' `
    '这里把“网络快照应用”和“画面逐帧运动”拆成两个阶段：网络阶段低频更新目标，渲染阶段高频追赶目标。这样既不会让网络回调直接操作 Transform，也不会让快照重复写入破坏平滑效果。' `
    '如果服务端两份快照之间客户端渲染了 6 帧，这 6 帧分别做了什么？如果下一份快照到达时子弹已经接近目标，新的 FromPosition 应该取哪里？' `
    '快照消失时仍由显示系统销毁实体；插值不会延长服务端投射物生命周期，也不会创建本地伤害。' `
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyProjectileDisplaySystem.cs' 123 158 @(127,130,135,146,154,155,156,157)

AddStep '第 9 步：服务端写入玩家死亡和复活倒计时' 'RoomPlayer 权威生命状态' `
    'DamagePlayer 修改 CurrentHp。HP 归零时设置 IsDead=true、RespawnTicksRemaining=固定 Tick 数，并清空输入。玩家实体没有被销毁，服务器只是把它标记为死亡；固定 Tick 继续倒计时，归零后恢复满 HP、存活状态和出生位置。' `
    '保留 RoomPlayer Entity 是为了让 Session、RoomPlayerId 和复活状态继续存在。销毁实体会让复活、快照映射和断线清理变复杂。' `
    '客户端自己倒计时 3 秒并复活，和服务端倒计时相比有什么风险？' `
    '服务端复活是唯一权威；客户端 DeathPanel 的倒计时只是显示服务端传来的 Tick。' `
    'ECSSurvioursServer/Server/Hotfix/Movement/PlayerMovementSimulationRunner.cs' 97 131 @(105,109,114,116,118,122)

AddStep '第 10 步：玩家快照把 HP、死亡和复活状态一起广播' '服务端 Movement 快照' `
    'PlayerSnapshotBroadcastHelper 为每个有效 Session 创建独立的 G2C_PlayerSnapshotMessage，把每个 RoomPlayer 的位置、LastProcessedInputTick、MaxHp、CurrentHp、IsDead 和 RespawnTicksRemaining 放进去，发送后 Dispose 对象池消息。' `
    '一份完整快照同时服务移动预测、HUD 血条、死亡视觉和复活恢复。每个 Session 使用独立消息，避免 Fantasy 对象池消息被多个连接共享后提前归还。' `
    '为什么快照里要包含房间 ID 和 ServerTick？' `
    '消息是状态快照，不是只通知“谁受伤了”；客户端可以用它覆盖本地旧状态。' `
    'ECSSurvioursServer/Server/Hotfix/Movement/PlayerSnapshotBroadcastHelper.cs' 18 78 @(41,56,64,69,70,71,72,73,74)

AddStep '第 11 步：客户端先接收快照到 NetworkManager' 'Fantasy Message Handler' `
    'G2C_PlayerSnapshotMessageHandler 检查当前 Session 和 RoomId，忽略旧房间消息，然后调用 FantasyNetworkManager.SetPositions。Handler 不直接改 ECS。' `
    '网络回调收到的是 Fantasy 对象池消息；NetworkManager 把它复制成普通 C# 快照，生命周期和 ECS World 解耦。' `
    '为什么 Handler 不直接找到本地玩家 Entity 并设置 HP？' `
    'Handler 可能发生在网络回调时机；ECS 统一由 Bridge/系统在主线程应用，更容易处理场景切换和 World 重建。' `
    'Assets/Scripts/FantasyNetScripts/Movement/G2C_PlayerSnapshotMessageHandler.cs' 11 42 @(20,29,34,38)

AddStep '第 12 步：FantasyNetworkEcsBridge 把纯值写入 ECS Buffer' '网络层到 ECS 层' `
    'Bridge 从 NetworkManager 读取 PlayerPositions，转换成 NetworkPlayerPosition Buffer；NetworkPlayerPosition 包含 RoomPlayerId、位置、HP、IsDead 和复活 Tick。ECS 系统只读取这个 Buffer，不接触 Session、List 或协议对象。' `
    '这是三层边界：Fantasy 消息 -> C# 托管快照 -> ECS 纯值。每层都有自己的生命周期，避免对象池消息或旧 World Entity 泄漏到下一局。' `
    '如果换房后不清空旧 Buffer，会出现什么样的幽灵玩家或幽灵 HP？' `
    'Bridge 复制的是服务端结果，不会在这里做伤害判定。' `
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 178 207 @(191,196,199,200,201,202,203)

AddStep '第 13 步：本地和远端玩家通过 RoomPlayerId 匹配快照' 'NetworkPlayerHealthSyncSystem' `
    '生命同步系统查询 NetworkRoomPlayer，用 RoomId + RoomPlayerId 在快照 Buffer 中找到对应状态，然后写入 CharacterCurrentHp、CharacterMaxHp 和 CharacterDead。这个查询同时覆盖本地和远端玩家。' `
    'RoomPlayerId 是房间内稳定映射键；Unity Entity 索引每次运行都可能不同，不能用 Entity.Index 做网络身份。' `
    '本地玩家和远端玩家是否应该各写一套 HP 同步代码？为什么合并更不容易出错？' `
    '如果玩家实体刚生成还没有 NetworkRoomPlayer，系统会用 NetworkPlayerIdentity 兜底应用本地快照。' `
    'Assets/Scripts/FantasyNetScripts/Player/NetworkPlayerHealthSyncSystem.cs' 30 132 @(48,61,75,94,97,100,108,115)

AddStep '第 14 步：死亡不是销毁玩家，而是隐藏视觉和停止玩法' '本地/远端共同死亡表现' `
    '收到 IsDead 后，系统启用 CharacterDead，清空移动、速度、命中意图和开火意图；同时递归玩家根实体、LinkedEntityGroup 和 Child，添加 DisableRendering。实体仍然存在，因此还能继续接收复活快照。' `
    '隐藏而不是销毁，保留了 NetworkRoomPlayer、生命组件、武器引用和复活所需状态。DisableRendering 只影响渲染，不会把 ECS 身份抹掉。' `
    '为什么死亡玩家不能继续移动或攻击？只隐藏模型够不够？' `
    '本地和远端都会执行同一套表现；敌人是否换目标由服务端 EnemyTargeting 决定。' `
    'Assets/Scripts/FantasyNetScripts/Player/NetworkPlayerHealthSyncSystem.cs' 136 263 @(145,158,164,177,181,207,231,245,258)

AddStep '第 15 步：本地武器也要跟随死亡状态隐藏' '领域、环绕和直线子弹' `
    '本地领域和环绕武器是独立 ECS Entity，不一定属于玩家的 LinkedEntityGroup。死亡时系统读取 CircleBulletWeaponOrbitReference 和 AreaBulletWeaponReference，给这些常驻武器添加 DisableRendering；同时查找 StraightBulletData.Owner == 本地玩家的飞行子弹并销毁。复活时移除 DisableRendering。' `
    '常驻武器属于玩家装备，复活后应复用；飞行子弹是一次性攻击实体，玩家死亡后继续飞行会造成错误表现，所以直接清理。远端视觉子弹 Owner=Entity.Null，不会误删。' `
    '为什么领域/环绕不直接 Destroy，而直线子弹要 Destroy？' `
    '这一步是客户端表现清理，不改变服务端伤害和敌人生命。' `
    'Assets/Scripts/FantasyNetScripts/Player/NetworkPlayerHealthSyncSystem.cs' 164 205 @(174,183,193,200)

AddStep '第 16 步：远端玩家离开成员快照后才销毁 Entity' 'NetworkRemotePlayerSpawnSystem' `
    '远端玩家系统每帧构建当前成员 RoomPlayerId 集合，遍历已有 RemotePlayerTag 实体。若实体不在最新成员、房间不一致、身份无效或重复，就通过 LinkedEntityGroup 销毁根实体和子实体。然后对新成员实例化远端角色。' `
    '远端玩家是“成员快照驱动”的实体。断线、换房或回到大厅时，服务端成员列表变化，客户端下一次 Bridge 更新后自然清理旧模型和武器。' `
    '为什么远端死亡不能走这个销毁逻辑？死亡玩家仍在房间成员快照里，只有 IsDead 变化，所以应隐藏而不是销毁。' `
    'LinkedEntityGroup 可能包含模型、碰撞和子实体；整体销毁才能避免残留。' `
    'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 22 108 @(39,57,69,82,91,101)

AddStep '第 17 步：敌人死亡和玩家离开是两种不同的移除' '敌人/玩家生命周期对比' `
    '敌人 HP 归零后立刻从服务端 room.Enemies 删除，客户端下一份敌人快照没有这个 ID，于是 NetworkEnemySpawnSystem 清理远端敌人 Entity。玩家死亡则仍在 room.Members 中，快照保留 RoomPlayerId、IsDead 和 HP，客户端只隐藏；玩家断线或离开房间后，成员快照才不再包含它，远端玩家系统才销毁 Entity。' `
    '敌人死亡是本局实体结束；玩家死亡是可复活状态。把两者都简单 Destroy 会丢失不同的生命周期语义。' `
    '看到模型消失时，如何判断是“死亡隐藏”还是“成员移除销毁”？' `
    '调试时看服务端日志和快照内容：有成员但 IsDead=true 是死亡；成员消失是离开。' `
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs' 107 165 @(118,126,141,151,160)

AddStep '第 18 步：服务端复活，客户端恢复所有表现' '复活闭环' `
    '服务端固定 Tick 把死亡玩家的 RespawnTicksRemaining 减到 0，恢复 IsDead=false、CurrentHp=MaxHp 和出生位置。下一份玩家快照到达后，客户端移除 CharacterDead、恢复碰撞、清零消融、移除 DisableRendering，并重新显示领域/环绕武器。新武器攻击系统会自动恢复工作。' `
    '复活是服务端状态变化，客户端只是应用快照。这样多个客户端会在同一个权威结果上恢复，而不是各自计时导致不同步。' `
    '复活后为什么不重新 Instantiate 玩家和武器？' `
    '复用实体可以保留身份、引用和 UI 绑定，也减少场景中重复实体。' `
    'ECSSurvioursServer/Server/Hotfix/Movement/PlayerMovementSimulationRunner.cs' 103 124 @(109,113,116,118,121)

$sourcePaths = @(
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto',
    'Assets/Scripts/Weapon/CircleBulletWeapon.cs',
    'Assets/Scripts/Weapon/AreaBulletWeapon.cs',
    'Assets/Scripts/Weapon/StraightBulletWeapon.cs',
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitIntent.cs',
    'Assets/Scripts/FantasyNetScripts/Combat/NetworkEnemyHitSender.cs',
    'ECSSurvioursServer/Server/Hotfix/Combat/C2G_EnemyHitMessageHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/Enemy/EnemyAttackSimulation.cs',
    'ECSSurvioursServer/Server/Hotfix/Enemy/EnemyTargeting.cs',
    'ECSSurvioursServer/Server/Hotfix/Movement/PlayerMovementSimulationRunner.cs',
    'ECSSurvioursServer/Server/Hotfix/Movement/PlayerSnapshotBroadcastHelper.cs',
    'Assets/Scripts/FantasyNetScripts/Movement/G2C_PlayerSnapshotMessageHandler.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs',
    'Assets/Scripts/FantasyNetScripts/Player/NetworkPlayerHealthSyncSystem.cs',
    'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs',
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemySpawnSystem.cs',
    'Assets/Scripts/FantasyNetScripts/Enemy/NetworkEnemyProjectileDisplaySystem.cs',
    'Assets/Scripts/FantasyNetScripts/Movement/NetworkPlayerPositionState.cs',
    'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs',
    'ECSSurvioursServer/Server/Entity/Enemy/Enemy.cs'
)

$stepHtml = [System.Text.StringBuilder]::new()
for ($i = 0; $i -lt $steps.Count; $i++) {
    $step = $steps[$i]; $id = Slug $step.Path
    $null = $stepHtml.Append(@"
<article class="flow-step" id="step-$i" data-index="$i">
  <div class="step-head"><span class="step-number">$($i + 1)</span><div><h2>$(Encode $step.Title)</h2><span class="actor">$(Encode $step.Actor)</span></div></div>
  <div class="step-grid">
    <section class="lesson"><div class="label">现在发生什么</div><p>$(Encode $step.Explanation)</p><div class="label">为什么这样设计</div><p>$(Encode $step.Why)</p><div class="question"><b>停下来想一想：</b>$(Encode $step.Question)</div><div class="caution"><b>本步骤边界：</b>$(Encode $step.Boundary)</div><button onclick="markDone($i)">标记本步骤已理解</button></section>
    <section class="code-panel"><div class="code-title"><span>正在执行的真实代码</span><a href="#$id-line-$($step.Start)">$(Encode $step.Path) L$($step.Start)-$($step.End)</a></div>$(CodeBlock $step.Path $step.Start $step.End $step.Highlight)</section>
  </div>
</article>
"@)
}

$fullHtml = [System.Text.StringBuilder]::new()
foreach ($path in $sourcePaths) {
    $id = Slug $path
    $null = $fullHtml.Append('<details class="source"><summary>' + (Encode $path) + '</summary>' + (FullCode $path) + '</details>')
}

$stepNav = [System.Text.StringBuilder]::new()
for ($i = 0; $i -lt $steps.Count; $i++) {
    $null = $stepNav.Append('<button class="nav-step" data-step="' + $i + '" onclick="go(' + $i + ')"><span>' + ($i + 1) + '</span>' + (Encode $steps[$i].Title) + '</button>')
}

$html = @"
<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>ECSSurvivors 网络战斗与玩家生命周期教程</title>
<style>
:root{--bg:#0c1118;--panel:#141d28;--panel2:#192534;--line:#2b3b4d;--text:#e8eef5;--muted:#9eb0c3;--blue:#62b1ff;--green:#6ee7b7;--orange:#ffc978;--red:#ff8b8b}*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.7 system-ui,"Microsoft YaHei",sans-serif}header{padding:30px 5vw;border-bottom:1px solid var(--line);background:#101923}header h1{margin:0 0 8px;font-size:28px}header p{max-width:1100px;color:var(--muted);margin:0}.layout{display:grid;grid-template-columns:300px minmax(0,1fr);max-width:1600px;margin:auto}.sidebar{position:sticky;top:0;height:100vh;overflow:auto;padding:22px 16px;border-right:1px solid var(--line);background:#101923}.sidebar h3{margin:0 0 12px;color:var(--blue)}.nav-step{display:flex;gap:9px;width:100%;border:0;border-left:3px solid transparent;background:none;color:var(--muted);text-align:left;padding:8px 7px;cursor:pointer}.nav-step span{min-width:22px;color:var(--blue)}.nav-step.active{background:var(--panel2);border-left-color:var(--blue);color:var(--text)}main{padding:30px 4vw}.progress{height:8px;background:#253342;border-radius:4px;margin:0 0 24px}.progress i{display:block;height:100%;width:0;background:var(--blue);border-radius:4px;transition:.2s}.flow-step{display:none;margin-bottom:38px}.flow-step.active{display:block}.step-head{display:flex;gap:15px;align-items:center}.step-number{display:grid;place-items:center;width:45px;height:45px;border-radius:50%;background:var(--blue);color:#07111b;font-weight:800;font-size:20px}.step-head h2{margin:0;font-size:24px}.actor{color:var(--green);font-size:13px}.step-grid{display:grid;grid-template-columns:minmax(280px,.8fr) minmax(420px,1.4fr);gap:18px;margin-top:18px}.lesson,.code-panel,.source{background:var(--panel);border:1px solid var(--line);border-radius:8px}.lesson{padding:20px}.label{color:var(--orange);font-weight:700;margin-top:12px}.label:first-child{margin-top:0}.question,.caution{padding:12px 14px;margin-top:16px;border-left:3px solid var(--blue);background:#10202d}.caution{border-left-color:var(--orange)}button{border:1px solid #3a89bd;background:#163b58;color:var(--text);padding:9px 13px;border-radius:5px;cursor:pointer;margin-top:18px}.code-panel{overflow:hidden}.code-title{display:flex;justify-content:space-between;gap:12px;padding:11px 14px;border-bottom:1px solid var(--line);color:var(--muted);font-size:13px}.code-title a{color:var(--blue);overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.code{margin:0;padding:12px;overflow:auto;max-height:560px;background:#0a0f15;font:12px/1.6 Consolas,monospace}.code-line{display:block;min-height:1.6em}.code-line.hot{background:rgba(98,177,255,.18)}.line-no{display:inline-block;width:45px;color:#607489;text-align:right;margin-right:15px;user-select:none}.line-text{white-space:pre}.sources{margin-top:42px}.sources h2{font-size:22px}.source{margin:8px 0;overflow:hidden}.source summary{cursor:pointer;padding:12px 15px;color:var(--blue);font-weight:700}.full-code{max-height:700px}.flow-controls{display:flex;justify-content:space-between;align-items:center;gap:12px;margin:22px 0}.flow-controls button{margin:0}.hint{color:var(--muted);font-size:13px}@media(max-width:900px){.layout{display:block}.sidebar{position:static;height:auto;border-right:0;border-bottom:1px solid var(--line)}.step-grid{grid-template-columns:1fr}.nav-step{display:inline-flex;width:auto;margin:3px}.sidebar nav{display:flex;flex-wrap:wrap}}
 </style></head><body><header><h1>ECSSurvivors 网络战斗、死亡、复活与实体生命周期</h1><p>这不是摘要，而是一份从真实文件和真实行号生成的逐步教程。你可以先按左侧步骤阅读，再展开底部完整源码。核心记忆：客户端提交意图，服务端决定结果；快照传递结果，ECS 系统负责表现；死亡隐藏不等于实体销毁，离开成员快照才会触发远端实体移除。</p></header><div class="layout"><aside class="sidebar"><h3>执行步骤</h3><nav>$($stepNav.ToString())</nav><p class="hint">快捷键：←/→ 切换步骤。理解状态保存在浏览器本地。</p></aside><main><div class="progress"><i id="bar"></i></div><div id="steps">$($stepHtml.ToString())</div><div class="flow-controls"><button onclick="prev()">← 上一步</button><span id="counter"></span><button onclick="next()">下一步 →</button></div><section class="sources"><h2>完整源码（当前工作区实时生成）</h2><p class="hint">下面不是关键代码摘录，而是本次流程涉及文件的完整内容。展开后可按真实行号对照上面的执行步骤。</p>$($fullHtml.ToString())</section></main></div><script>
const total=$($steps.Count),key='combat-guide-done';let current=0;const done=JSON.parse(localStorage.getItem(key)||'{}');function render(){document.querySelectorAll('.flow-step').forEach((e,i)=>e.classList.toggle('active',i===current));document.querySelectorAll('.nav-step').forEach((e,i)=>e.classList.toggle('active',i===current));document.getElementById('bar').style.width=((current+1)/total*100)+'%';document.getElementById('counter').textContent=(current+1)+' / '+total;location.hash='step-'+current}function go(i){current=Math.max(0,Math.min(total-1,i));render()}function next(){go(current+1)}function prev(){go(current-1)}function markDone(i){done[i]=true;localStorage.setItem(key,JSON.stringify(done));document.querySelector('.nav-step[data-step="'+i+'"]').style.color='var(--green)'}document.addEventListener('keydown',e=>{if(e.key==='ArrowRight')next();if(e.key==='ArrowLeft')prev()});render();
</script></body></html>
"@
[System.IO.File]::WriteAllText($output, $html, [System.Text.UTF8Encoding]::new($false))
Write-Host "Generated $output with $($steps.Count) steps and $($sourcePaths.Count) complete source files."
