# Requires PowerShell 7. Run with:
# pwsh -NoProfile -File Doc/GenerateNetworkWaveRestartGuide.ps1
$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $PSScriptRoot 'NetworkWaveRestartGuide.html'

function Encode([string]$value) { [System.Net.WebUtility]::HtmlEncode($value) }
function Slug([string]$path) { (($path -replace '[^A-Za-z0-9]+', '-').Trim('-')).ToLowerInvariant() }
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
    for ($i = $start; $i -le $end; $i++) {
        $class = if ($highlight -contains $i) { 'code-line hot' } else { 'code-line' }
        $null = $builder.Append('<span class="' + $class + '"><span class="line-no">' + $i +
            '</span><span class="line-text">' + (Encode $source[$i - 1]) + "</span></span>`n")
    }
    '<pre class="code"><code>' + $builder.ToString() + '</code></pre>'
}
function FullCode([string]$path) {
    $source = ReadSource $path
    $id = Slug $path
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
        Title=$title; Actor=$actor; Explanation=$explanation; Why=$why; Question=$question
        Boundary=$boundary; Path=$path; Start=$start; End=$end; Highlight=$highlight
    })
}

AddStep '先看完整状态机：一局网络 Wave 如何结束并重开' '总览' `
    '一局联机流程可以看成四个服务端状态：Playing（波次进行中）、WaveEnded（当前波次结束等待）、Victory/Defeat（本局结算），以及全员确认后的新一局 Playing。服务端决定状态，客户端只接收快照并把状态写入 ECS，再让 HUD、NotifyView 和 RestartPanel 表现出来。' `
    '如果让两个客户端各自计算波次结束时间、敌人数量或重新开始时刻，帧率和网络延迟会让两端进入不同状态。把状态机放在服务端，所有客户端只显示同一个结果，才有唯一真相。' `
    '请先记住：WaveState 是“现在处于哪个阶段”，CurrentWaveNumber 是“第几波”，IsWaveEnded 是“当前波是否进入清场等待”，它们不是同一个字段。' `
    '本教程关注已完成的 V1 联机 Wave、提示、结算和重新开始；属性升级/商店的联机同步仍是下一阶段。' `
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 110 235 @(119,154,219)

AddStep '第 1 步：房间进入 Playing，启动两个服务端固定 Tick' '服务端 Room Handler' `
    '房主开始请求通过后，C2G_StartRoomRequestHandler 先切换房间状态，再启动 Movement 的玩家位置循环和 Enemy 的敌人/Wave 循环。两个循环都是 Scene 级定时器，但职责不同：Movement 负责玩家位置，Enemy 循环负责敌人、攻击和 Wave。' `
    'Wave 逻辑必须有稳定的服务端时钟。它不能依赖某个客户端是否聚焦窗口，也不能依赖客户端帧率。固定 Tick 是服务端每次按固定时间步推进游戏状态的心跳。' `
    '为什么重新开始时必须同时启动 Movement 和 Enemy 两个定时器？只启动敌人会出现什么现象？' `
    '这一步只启动循环，不会在 Handler 里直接生成所有敌人；具体每个房间如何推进由下一步 Wave 模块完成。' `
    'ECSSurvioursServer/Server/Hotfix/Room/C2G_StartRoomRequestHandler.cs' 22 67 @(29,47,55,57,62,65)

AddStep '第 2 步：每次 Enemy Tick 先增加 ServerTick，再逐房间推进' '服务端 EnemySimulationRunner' `
    'EnemySimulationRunner 的定时器每次回调先让 Scene 级 ServerTick 加一，然后遍历所有房间。每个房间独立执行自己的敌人移动、敌人攻击和 WaveSimulationRunner.RunTick，最后用同一个 ServerTick 广播敌人快照和 Wave 快照。' `
    '多个房间可能处于不同波次，因此不能有一个全局 CurrentWaveNumber。Room 内保存各自的 EnemyWaveIndex、剩余生成数和计时器；Scene 的 ServerTick 只负责给快照排序。' `
    '如果 A 房间正在第 1 波、B 房间正在第 3 波，哪一个字段必须是每个 Room 独立保存的？' `
    'EnemySimulationRunner 只在 WavePlaying 时运行移动、攻击和 Wave 推进；结算状态仍会广播快照，但不会继续生成或攻击。' `
    'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs' 93 122 @(95,97,108,110,111,112,117,118)

AddStep '第 3 步：WaveSimulationRunner 推进一间房间的一小步' '服务端 Wave 模块' `
    'Wave 模块先过滤非 Playing 状态，再检查是否所有成员都死亡。只有全员死亡才判定 Defeat；单个玩家死亡仍由玩家复活逻辑倒计时。随后它累加本房间的 EnemyWaveElapsedTime，并依据当前波次规则决定继续生成、等待清场或进入下一波。' `
    '把 Wave 单独放在 Wave 文件夹，是为了让“何时切波”与“敌人如何移动/攻击”分开。Enemy 模块提供 SpawnNextEnemy 和 ClearRoomEnemies 等能力，但不负责决定阶段。' `
    '为什么单个玩家死亡不能直接结束 Wave？因为本项目的规则是死亡后 3 秒服务端复活，只有所有成员同时死亡才是整局失败。' `
    '当前服务端波次规则仍是 EnemyConstants.Waves 手动配置，后续接入 Luban 时替换配置来源，不改变状态机。' `
    'ECSSurvioursServer/Server/Hotfix/Wave/WaveSimulationRunner.cs' 10 77 @(15,22,29,36,43,50,61,65,73)

AddStep '第 4 步：当前波次如何结束' '服务端 Wave 模块' `
    '有两种结束方式。第一种是持续时间到达：服务端清理剩余敌人，标记 IsWaveEnded。第二种是所有计划敌人都已生成且场上敌人被击杀：Enemy 数量为 0 后开始累计 WaveClearDelay，等待时间达到后进入下一波。最后一波且不循环时调用 Finish，写入 Victory。' `
    '客户端不能自己数敌人来决定切波，因为敌人快照可能延迟或丢失。服务端的 room.Enemies 集合才是权威集合，客户端下一份空快照只负责清理表现。' `
    '波次刚生成完敌人但场上还有敌人时，为什么要把 EnemyWaveClearTimer 清零？' `
    'Finish 会把房间写入 Victory 或 Defeat，并清理服务端敌人；之后定时器可能停止，但状态实体必须保留 ServerTick。' `
    'ECSSurvioursServer/Server/Hotfix/Wave/WaveSimulationRunner.cs' 19 145 @(38,43,55,60,68,72,91,104,113,125,131,139)

AddStep '第 5 步：WaveStateBroadcastHelper 生成服务端 Wave 快照' '服务端网络广播' `
    '广播器把 Room 当前字段转换成 G2C_WaveStateMessage：RoomId、ServerTick、WaveState、当前波次、剩余敌人、剩余秒数、IsWaveEnded 和 HasBoss。剩余敌人等于“还没生成的数量 + 当前场上敌人数量”。每个 Session 使用独立对象池消息。' `
    '快照是某个时刻的完整状态，不是“波次加一”这种只描述变化的事件。客户端即使漏掉中间一份，也能用下一份完整状态恢复。' `
    '为什么 RemainingSeconds 使用服务端的 ceil，而不是客户端自己的 Time.deltaTime？' `
    'WaveState=0 表示进行中，1 表示胜利，2 表示失败；客户端代码按这些协议约定表现 UI。' `
    'ECSSurvioursServer/Server/Hotfix/Wave/WaveStateBroadcastHelper.cs' 9 45 @(10,22,24,25,26,30,33,40,44)

AddStep '第 6 步：客户端 Handler 复制对象池消息，不直接改 ECS' 'Unity Fantasy Handler' `
    'G2C_WaveStateMessageHandler 收到消息后先检查 Session 是否仍是当前连接，再交给 FantasyNetworkManager.SetWaveState。Manager 把协议对象复制成 NetworkWaveSnapshot 这样的普通 C# 数据，网络对象池消息随后由框架回收。' `
    '网络回调的生命周期和 ECS World 生命周期不同。先复制纯值，Bridge 才能在 ECS 主线程按自己的时机读取，不会把已回收的 Fantasy 消息引用带进 ECS。' `
    '如果旧房间的 Wave 消息晚到，为什么 Handler/Manager 必须校验 RoomId 和 ServerTick？' `
    'SetWaveState 会拒绝更小的 ServerTick，保证旧结算状态不能覆盖新一局。' `
    'Assets/Scripts/FantasyNetScripts/Wave/G2C_WaveStateMessageHandler.cs' 9 35 @(15,20,23,27,31)

AddStep '第 7 步：FantasyNetworkManager 拒绝旧快照并保存最新状态' '客户端网络管理器' `
    'Manager 收到 Wave 消息时，要求 RoomId 与当前房间一致，并要求新 ServerTick 不小于上一份快照。通过校验后，才创建新的 NetworkWaveSnapshot。这个 snapshot 不含 Session，不含 ECS Entity，只保存 UI 和 Bridge 需要的值。' `
    'ServerTick 是服务端模拟时钟，不是客户端帧数，也不是输入 Tick。它的用途是判断快照新旧，防止延迟到达的旧消息让波次从进行中倒退回胜利或反过来。' `
    '为什么重新开始修复中不能把 ServerTick 重置为 0？' `
    '服务端停止定时器时保留 EnemySimulationState 和 MovementSimulationState，下一局继续使用递增序号。' `
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 510 531 @(514,516,522,524,529)

AddStep '第 8 步：FantasyNetworkEcsBridge 把快照写成 NetworkWaveState' '网络层到 ECS 层' `
    'Bridge 每帧从 Manager 读取 NetworkWaveSnapshot，写入 ECS 单例 NetworkWaveState。它把托管 List、Fantasy Session 和协议消息隔离在网络层，ECS/UI 只读取 IsValid、WaveState、CurrentWaveNumber、RemainingEnemies 和 RemainingSeconds。' `
    '这就是“快照应用到 ECS”的关键：服务端状态不会直接操作客户端 Entity，而是先转成纯值组件。WaveStatusBridge 和 NotifyBridge 因此可以像读取单机 ECS 状态一样读取联机状态。' `
    '如果网络状态无效，为什么 Bridge 不能把旧的 NetworkWaveState 继续当作有效状态？' `
    '无网络时 ECS 仍保留单机 EnemyWaveState 回退路径，单机模式不会因为联机字段不存在而失效。' `
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 293 309 @(294,297,299,301,302,303,304,305,306,308)

AddStep '第 9 步：WaveStatusBridge 更新 HUD 的波次、敌人和倒计时' '客户端 ECS-to-UI Bridge' `
    'WaveStatusBridge 优先查询 NetworkWaveState。有效时，它把服务端快照的当前波次、剩余敌人、剩余秒数、是否显示计时器、是否波次结束和是否对局结束写入 ViewModel。View 不需要知道网络或 Fantasy。' `
    'UI 只负责显示 ViewModel，Bridge 负责把 ECS 状态翻译成 UI 状态。这让网络模式和单机模式共享同一个 WaveStatusView。' `
    '为什么波次结束时计时器应该隐藏或显示“波次结束”，而不是继续显示上一波剩余秒数？' `
    '无有效 NetworkWaveState 时才读取单机 EnemyWaveState，并计算本地单机的剩余敌人和时间。' `
    'Assets/Scripts/UI/Bridge/WaveStatusBridge.cs' 20 78 @(26,31,36,40,45,50,66,74)

AddStep '第 10 步：切波时 NotifyBridge 只提示一次' '客户端通知 UI' `
    'NotifyBridge 同样优先读取 NetworkWaveState。当 RoomId 变化时清空去重游标；当 CurrentWaveNumber 变化、WaveState=Playing 且当前波没有结束时，显示“第 X 波次开始”。如果 HasBoss 为 true，再追加“高危Boss出现”。同一波的后续快照不会重复弹窗。' `
    '服务端每个固定 Tick 都会广播 Wave 快照，客户端会收到很多份相同 CurrentWaveNumber。lastShownRoomId + lastShownWaveNumber 是表现层去重，不会过滤真正的网络状态。' `
    '为什么去重键必须包含 RoomId？如果只记录波次编号，重新进入新房间的第 1 波会发生什么？' `
    '通知显示时间由客户端 UI 的 2 秒表现计时控制，它不参与服务端 Wave 计时，也不决定何时进入下一波。' `
    'Assets/Scripts/UI/Bridge/NotifyBridge.cs' 20 88 @(30,39,45,52,59,63,76,82)

AddStep '第 11 步：结算状态让 RestartPanel 出现' '客户端结算 UI' `
    'RestartPanelBridge 每帧查询 NetworkWaveState。当 WaveState=1 或 2 时，它关闭升级、商店和死亡面板，然后显示 RestartPanel。联机结束时按钮保持可点击，因为点击不是本地重载场景，而是提交重新开始确认。' `
    '客户端不能因为自己收到结算状态就直接 LoadScene，否则 A 可能进入下一局而 B 还停留在上一局。重新开始必须由服务端判断房间内是否全员同意。' `
    '为什么联机 RestartPanel 的按钮不应该在结算出现时直接禁用？' `
    '单机仍然保留原来的 UIManager.RestartGameAsync，本教程重点是联机分支。' `
    'Assets/Scripts/UI/Bridge/RestartPanelBridge.cs' 30 108 @(39,48,56,63,69,76,86,101)

AddStep '第 12 步：每个客户端点击一次，发送重新开始确认' '客户端网络请求' `
    '联机结算时 BtnRestart 调用 SendNetworkRestart。它检查当前 Session 有效，设置本地按钮暂时不可交互防止重复点击，然后调用生成的 Session.C2G_RestartRoomMessage()。客户端此时不切换场景、不清敌人、不修改 Wave。' `
    '按钮点击只是“我同意重开”的意图。真正的重新开始时刻必须由服务端广播，避免两个客户端不同步。' `
    '为什么点击后本客户端仍然停在结算界面是正确的？' `
    '如果服务端拒绝请求或另一名玩家没有点击，面板会继续显示；这是等待状态，不是卡死。' `
    'Assets/Scripts/UI/Bridge/RestartPanelBridge.cs' 69 105 @(76,86,95,101)

AddStep '第 13 步：服务端按 Session 记录 IsRestartReady' '服务端 Room Handler' `
    'C2G_RestartRoomMessageHandler 通过当前 Session 反查 RoomPlayer，调用 TryRestartRoom。TryRestartRoom 只接受 Playing 且 Wave 已结束的房间，将当前成员 IsRestartReady 设为 true；只要还有一名成员未确认，就返回 restarted=false。' `
    '服务端不接受客户端上传的 RoomId 或 RoomPlayerId 作为身份依据，Session 才是 Fantasy 当前连接的真实身份。这样玩家不能伪造“别人已经准备”。' `
    '如果 A 点击后 B 没点击，服务端应该重置玩家和敌人吗？' `
    '处理器会广播 RoomState，让所有客户端可以知道哪些成员已经确认；但只有全员完成才调用重置。' `
    'ECSSurvioursServer/Server/Hotfix/Room/C2G_RestartRoomMessageHandler.cs' 13 35 @(16,18,25,29,32)

AddStep '第 14 步：全员确认后服务端原子重置一局' '服务端 Room + Wave' `
    '全员 IsRestartReady 后，服务端清空每个玩家的确认、位置、HP、死亡、复活倒计时、输入和攻击缓存；然后调用 PlayerMovementSimulationRunner.StartFixedTick 和 EnemySimulationRunner.Start。EnemySimulationRunner.ResetRoom 清理旧敌人，把波次索引、剩余生成数、计时器和 WaveState 恢复到第 1 波。' `
    '重置动作在服务端一次完成，客户端不用猜哪些字段要清理。Movement 和 Enemy 是两个独立的 Scene 定时器，必须同时恢复。角色和武器选择保留，因为这是“重新打一局”，不是回到角色选择场景。' `
    '为什么这里只重置房间内运行状态，不重新创建网络 Session 或 RoomPlayerId？' `
    'RoomPlayerId 继续标识同一名房间成员，客户端已有 ECS 玩家和武器可以接收新快照并恢复显示。' `
    'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 379 435 @(383,395,402,411,417,419,421,430,431,433)

AddStep '第 15 步：新一局快照关闭结算面板并恢复第 1 波' '客户端重新进入 Playing' `
    '服务端立即广播新的进行中 Wave 快照，随后固定 Tick 继续广播玩家、敌人和 Wave 状态。客户端 Manager 接受更大的 ServerTick，Bridge 写入 WaveState=0，RestartPanelBridge 的 TryGetEndState 返回非结算状态，于是隐藏 RestartPanel 并重置本地按钮状态。WaveStatusBridge 显示第 1 波，NotifyBridge 显示一次第 1 波开始提示。' `
    '这里形成完整闭环：服务端重置状态 -> Wave 快照 -> Manager 纯值快照 -> ECS NetworkWaveState -> 三个 UI Bridge。没有任何 UI 直接修改服务端状态。' `
    '如果服务端新一局把 ServerTick 重新设为 0，客户端会发生什么？' `
    'ServerTick 必须跨局递增；停止定时器时只移除 Timer，不能 Dispose Scene 级模拟状态。' `
    'Assets/Scripts/UI/Bridge/RestartPanelBridge.cs' 30 82 @(39,48,51,52,57,61,64,78)

$sourcePaths = @(
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto',
    'ECSSurvioursServer/Server/Hotfix/Room/C2G_StartRoomRequestHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/Enemy/EnemySimulationRunner.cs',
    'ECSSurvioursServer/Server/Hotfix/Wave/WaveSimulationRunner.cs',
    'ECSSurvioursServer/Server/Hotfix/Wave/WaveStateBroadcastHelper.cs',
    'ECSSurvioursServer/Server/Hotfix/Room/C2G_RestartRoomMessageHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs',
    'Assets/Scripts/FantasyNetScripts/Wave/G2C_WaveStateMessageHandler.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs',
    'Assets/Scripts/UI/Bridge/WaveStatusBridge.cs',
    'Assets/Scripts/UI/Bridge/NotifyBridge.cs',
    'Assets/Scripts/UI/Bridge/RestartPanelBridge.cs'
)

$stepHtml = [System.Text.StringBuilder]::new()
for ($i = 0; $i -lt $steps.Count; $i++) {
    $step = $steps[$i]
    $id = Slug $step.Path
    $null = $stepHtml.Append(@"
<article class="flow-step" data-step="$i"><div class="step-head"><div class="step-number">$($i + 1)</div><div><div class="actor">$(Encode $step.Actor)</div><h2>$(Encode $step.Title)</h2></div></div><div class="step-grid"><section class="lesson"><div class="label">这一段发生什么</div><p>$(Encode $step.Explanation)</p><div class="label">为什么这样设计</div><p>$(Encode $step.Why)</p><div class="question"><strong>想一想</strong><br>$(Encode $step.Question)</div><div class="caution"><strong>边界</strong><br>$(Encode $step.Boundary)</div><button onclick="markDone($i)">我已理解这一步</button></section><section class="code-panel"><div class="code-title"><span>正在执行的真实代码</span><a href="#$id-line-$($step.Start)">$(Encode $step.Path) L$($step.Start)-$($step.End)</a></div>$(CodeBlock $step.Path $step.Start $step.End $step.Highlight)</section></div></article>
"@)
}

$fullHtml = [System.Text.StringBuilder]::new()
foreach ($path in $sourcePaths) {
    $null = $fullHtml.Append('<details class="source"><summary>' + (Encode $path) + '</summary>' + (FullCode $path) + '</details>')
}

$stepNav = [System.Text.StringBuilder]::new()
for ($i = 0; $i -lt $steps.Count; $i++) {
    $null = $stepNav.Append('<button class="nav-step" data-step="' + $i + '" onclick="go(' + $i + ')"><span>' + ($i + 1) + '</span>' + (Encode $steps[$i].Title) + '</button>')
}

$html = @"
<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>ECSSurvivors 联机 Wave、提示、结算与重新开始教程</title>
<style>
:root{--bg:#0c1118;--panel:#141d28;--panel2:#192534;--line:#2b3b4d;--text:#e8eef5;--muted:#9eb0c3;--blue:#62b1ff;--green:#6ee7b7;--orange:#ffc978}*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.75 system-ui,"Microsoft YaHei",sans-serif}header{padding:30px 5vw;border-bottom:1px solid var(--line);background:#101923}header h1{margin:0 0 8px;font-size:28px}header p{max-width:1200px;color:var(--muted);margin:0}.layout{display:grid;grid-template-columns:320px minmax(0,1fr);max-width:1700px;margin:auto}.sidebar{position:sticky;top:0;height:100vh;overflow:auto;padding:22px 16px;border-right:1px solid var(--line);background:#101923}.sidebar h3{margin:0 0 12px;color:var(--blue)}.nav-step{display:flex;gap:9px;width:100%;border:0;border-left:3px solid transparent;background:none;color:var(--muted);text-align:left;padding:8px 7px;cursor:pointer}.nav-step span{min-width:24px;color:var(--blue)}.nav-step.active{background:var(--panel2);border-left-color:var(--blue);color:var(--text)}main{padding:30px 4vw}.progress{height:8px;background:#253342;border-radius:4px;margin:0 0 24px}.progress i{display:block;height:100%;width:0;background:var(--blue);border-radius:4px;transition:.2s}.flow-step{display:none;margin-bottom:38px}.flow-step.active{display:block}.step-head{display:flex;gap:15px;align-items:center}.step-number{display:grid;place-items:center;width:45px;height:45px;border-radius:50%;background:var(--blue);color:#07111b;font-weight:800;font-size:20px}.step-head h2{margin:0;font-size:24px}.actor{color:var(--green);font-size:13px}.step-grid{display:grid;grid-template-columns:minmax(300px,.85fr) minmax(440px,1.5fr);gap:18px;margin-top:18px}.lesson,.code-panel,.source{background:var(--panel);border:1px solid var(--line);border-radius:8px}.lesson{padding:20px}.label{color:var(--orange);font-weight:700;margin-top:12px}.label:first-child{margin-top:0}.question,.caution{padding:12px 14px;margin-top:16px;border-left:3px solid var(--blue);background:#10202d}.caution{border-left-color:var(--orange)}button{border:1px solid #3a89bd;background:#163b58;color:var(--text);padding:9px 13px;border-radius:5px;cursor:pointer;margin-top:18px}.code-panel{overflow:hidden}.code-title{display:flex;justify-content:space-between;gap:12px;padding:11px 14px;border-bottom:1px solid var(--line);color:var(--muted);font-size:13px}.code-title a{color:var(--blue);overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.code{margin:0;padding:12px;overflow:auto;max-height:560px;background:#0a0f15;font:12px/1.6 Consolas,monospace}.code-line{display:block;min-height:1.6em}.code-line.hot{background:rgba(98,177,255,.18)}.line-no{display:inline-block;width:45px;color:#607489;text-align:right;margin-right:15px;user-select:none}.line-text{white-space:pre}.sources{margin-top:42px}.sources h2{font-size:22px}.source{margin:8px 0;overflow:hidden}.source summary{cursor:pointer;padding:12px 15px;color:var(--blue);font-weight:700}.full-code{max-height:740px}.flow-controls{display:flex;justify-content:space-between;align-items:center;gap:12px;margin:22px 0}.flow-controls button{margin:0}.hint{color:var(--muted);font-size:13px}@media(max-width:900px){.layout{display:block}.sidebar{position:static;height:auto;border-right:0;border-bottom:1px solid var(--line)}.step-grid{grid-template-columns:1fr}.nav-step{display:inline-flex;width:auto;margin:3px}.sidebar nav{display:flex;flex-wrap:wrap}}
</style></head><body><header><h1>ECSSurvivors 联机 Wave、提示、结算与重新开始</h1><p>这是一份从真实文件和真实行号生成的逐步教程。你可以按左侧步骤阅读，右侧对照正在执行的代码，最后展开完整源码。核心记忆：服务端推进状态，Wave 快照传递结果，ECS Bridge 应用快照，三个 UI Bridge 分别负责 HUD、波次提示和结算面板；全员重新开始后服务端统一重置。</p></header><div class="layout"><aside class="sidebar"><h3>执行步骤</h3><nav>$($stepNav.ToString())</nav><p class="hint">快捷键：←/→ 切换步骤。理解状态会保存在浏览器本地。</p></aside><main><div class="progress"><i id="bar"></i></div><div id="steps">$($stepHtml.ToString())</div><div class="flow-controls"><button onclick="prev()">← 上一步</button><span id="counter"></span><button onclick="next()">下一步 →</button></div><section class="sources"><h2>完整源码</h2><p class="hint">下方是本流程涉及文件的完整当前版本，不是关键代码摘录。展开后可按真实行号与上面步骤对照。</p>$($fullHtml.ToString())</section></main></div><script>
const total=$($steps.Count),key='wave-restart-guide-done';let current=0;const done=JSON.parse(localStorage.getItem(key)||'{}');function render(){document.querySelectorAll('.flow-step').forEach((e,i)=>e.classList.toggle('active',i===current));document.querySelectorAll('.nav-step').forEach((e,i)=>e.classList.toggle('active',i===current));document.getElementById('bar').style.width=((current+1)/total*100)+'%';document.getElementById('counter').textContent=(current+1)+' / '+total;location.hash='step-'+current}function go(i){current=Math.max(0,Math.min(total-1,i));render()}function next(){go(current+1)}function prev(){go(current-1)}function markDone(i){done[i]=true;localStorage.setItem(key,JSON.stringify(done));document.querySelector('.nav-step[data-step="'+i+'"]').style.color='var(--green)'}document.addEventListener('keydown',e=>{if(e.key==='ArrowRight')next();if(e.key==='ArrowLeft')prev()});render();
</script></body></html>
"@
[System.IO.File]::WriteAllText($output, $html, [System.Text.UTF8Encoding]::new($false))
Write-Host "Generated $output with $($steps.Count) steps and $($sourcePaths.Count) complete source files."
