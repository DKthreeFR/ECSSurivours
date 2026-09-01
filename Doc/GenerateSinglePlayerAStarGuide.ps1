$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $PSScriptRoot 'SinglePlayerAStarGuide.html'

$sourcePaths = @(
    'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarComponents.cs',
    'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarGridSystem.cs',
    'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs',
    'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarMoveSystem.cs',
    'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarDebugView.cs',
    'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarDebugViewSystem.cs',
    'Assets/Scripts/Authoring/EnemyAuthoring/EnemyAuthoring.cs',
    'Assets/Scripts/Authoring/EnemyAuthoring/YuanChengEnemyAuthoring.cs',
    'Assets/Scripts/Authoring/EnemyAuthoring/BossOneAuthoring.cs',
    'Assets/Scripts/Authoring/CharacterAuthoring/CharacterAuthoring.cs'
)

function Get-Slug([string]$value) {
    return (($value.ToLowerInvariant() -replace '[^a-z0-9]+', '-') -replace '(^-|-$)', '')
}

function Convert-Code([string]$relativePath, [int]$start = 1, [int]$end = 0) {
    $path = Join-Path $root $relativePath
    if (-not (Test-Path -LiteralPath $path)) {
        return "<div class='warning'>源码文件不存在：$relativePath</div>"
    }

    $lines = @(Get-Content -LiteralPath $path -Encoding UTF8)
    if ($end -le 0 -or $end -gt $lines.Count) { $end = $lines.Count }
    $start = [Math]::Max(1, $start)
    $slug = Get-Slug $relativePath
    $htmlLines = for ($index = $start - 1; $index -lt $end; $index++) {
        $number = $index + 1
        $encoded = [System.Net.WebUtility]::HtmlEncode([string]$lines[$index])
        $id = "$slug-line-$number"
        "<span class='code-line' id='$id'><span class='line-no'>$number</span><span class='line-text'>$encoded</span></span>"
    }
    return "<pre class='code'><code>$($htmlLines -join ([Environment]::NewLine))</code></pre>"
}

function New-Step([int]$index, [string]$title, [string]$actor, [string]$lesson, [string]$code, [string]$sourceRef) {
    return @"
<article class='flow-step' id='step-$index' data-index='$index'>
  <div class='step-head'><span class='step-number'>$($index + 1)</span><div><h2>$title</h2><span class='actor'>$actor</span></div></div>
  <div class='step-grid'><section class='lesson'>$lesson<button onclick='markDone($index)'>标记本步骤已理解</button></section>
  <section class='code-panel'><div class='code-title'><span>本步骤执行的真实代码</span><a href='$sourceRef'>跳到下方完整源码</a></div>$code</section></div>
  <div class='flow-controls'><button onclick='prev()'>← 上一步</button><span class='hint'>步骤 $($index + 1) / <span class='total-steps'></span>　可使用键盘 ← / →</span><button onclick='next()'>下一步 →</button></div>
</article>
"@
}

$steps = @()
$steps += New-Step 0 '先建立总流程：敌人怎样从出生走到玩家身边' '总览' @'
<div class='label'>你要跟着什么走</div><p>单机 A* 不是一个“神奇移动组件”，而是一条按顺序运行的数据流水线：场景中的 NavMesh 先变成二维可走网格；敌人实体保存自己的寻路状态；路径系统收集需要重算的敌人；并行 Job 搜索路径；结果写回 DynamicBuffer；移动系统消费路径并写入 CharacterMoveDirection；原有 CharacterMoveSystem 再负责速度和旋转。</p>
<div class='flow'><span>NavMesh</span><b>→</b><span>网格</span><b>→</b><span>A* Job</span><b>→</b><span>路径 Buffer</span><b>→</b><span>移动方向</span><b>→</b><span>物理速度</span></div>
<div class='note'><b>先记住边界：</b>A* 只解决“绕哪条路走”。它不负责敌人生命、攻击、掉落或波次，也不直接改 Transform。这样原来的攻击和角色移动代码仍然可以复用。</div>
<div class='question'><b>读完本页后能回答：</b>哪一层知道障碍？哪一层计算路线？哪一层真正让实体移动？</div>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarGridSystem.cs' 8 21) '#src-singleplayerastargridsystem'
$steps += New-Step 1 '第 1 步：场景加载后，系统先确认这是单机' 'GridSystem / OnUpdate' @'
<div class='label'>代码什么时候执行</div><p><code>SinglePlayerAStarGridSystem</code> 属于 ECS 的 <code>SceneSystemGroup</code>，并且排在该组末尾。它每帧都会进入 <code>OnUpdate</code>，但只会在网格还没有构建时继续往下执行。</p>
<div class='label'>为什么联机要退出</div><p>联机敌人的位置由服务端快照决定，客户端不应该再用本地 A* 改它们。代码检测到有效的 <code>NetworkPlayerIdentity</code> 就记录一次日志并返回；同时后面的寻路查询也排除 <code>NetworkEnemyTag</code>。</p>
<div class='caution'><b>常见误解：</b>“系统创建了”不代表“网格已经创建了”。SubScene/NavMesh 尚未加载时，系统会继续等待。</div>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarGridSystem.cs' 14 55) '#src-singleplayerastargridsystem'
$steps += New-Step 2 '第 2 步：读取 NavMesh 范围，决定网格大小' 'GridSystem / Build' @'
<div class='label'>NavMesh 在这里扮演什么角色</div><p>Unity 的 NavMesh 已经知道哪些三角形可行走。系统调用 <code>NavMesh.CalculateTriangulation()</code> 读取它的顶点范围，只把范围转换成规则的 XZ 网格。A* 后续只看网格，不会每次搜索都重新读取 NavMesh。</p>
<div class='label'>网格坐标</div><p><code>CellSize=1</code> 表示一个格子约 1 米。<code>Origin</code> 是左下角，<code>Width/Height</code> 是横纵格子数量；如果地图超过 <code>MaxGridSide=512</code>，系统会报错等待调参，不会创建一个危险的超大数组。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarGridSystem.cs' 56 91) '#src-singleplayerastargridsystem'
$steps += New-Step 3 '第 3 步：逐格采样，把障碍转换成 Walkable' 'GridSystem / NavMesh.SamplePosition' @'
<div class='label'>一格怎样判定能不能走</div><p>代码计算每个格子的中心点，然后调用 <code>NavMesh.SamplePosition</code>。采样成功就把对应数组元素设为 <code>1</code>，失败就是 <code>0</code>。因此墙、不可走区域和烘焙空洞会进入 A* 的障碍数据。</p>
<div class='note'><b>为什么不是碰撞检测：</b>这是地图静态数据的预处理。运行中 A* 只查询一个字节，不需要反复做物理检测，所以搜索更稳定。</div>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarGridSystem.cs' 92 125) '#src-singleplayerastargridsystem'
$steps += New-Step 4 '第 4 步：把临时数组复制进 ECS Blob，并发布 IsReady' 'GridSystem / ECS 数据发布' @'
<div class='label'>为什么要 BlobAsset</div><p>采样用的 <code>NativeArray</code> 是临时工作内存，不能让每个敌人的 Job 长期引用。代码用 <code>BlobBuilder</code> 把 Walkable 复制到持久 Blob，再创建一个 ECS Entity，挂上 <code>SinglePlayerAStarGridState</code>。</p>
<div class='label'>这一刻意味着什么</div><p>当 <code>IsReady=true</code> 时，路径系统和调试系统才可以开始工作。成功日志中的 <code>Walkable=7632/10000</code> 就是可走格子与总格子的数量。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarGridSystem.cs' 126 156) '#src-singleplayerastargridsystem'
$steps += New-Step 5 '第 5 步：敌人实体携带 A* 所需的最小状态' 'Baker / ECS 组件' @'
<div class='label'>实体上保存什么</div><p><code>SinglePlayerAStarAgent</code> 保存当前路径索引、重算计时器、目标格和是否有路径；<code>SinglePlayerAStarPathNode</code> Buffer 按顺序保存路径格子；<code>SinglePlayerAStarMeleeTag</code> 是“由单机 A* 接管”的明确标记。</p>
<div class='label'>坐标转换</div><p><code>WorldToCell</code> 把敌人/玩家世界坐标变成网格坐标，<code>CellToWorld</code> 再把格子中心变回世界坐标。A* 内部只处理 <code>int2</code>，移动表现才回到世界坐标。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarComponents.cs' 1 80) '#src-singleplayerastarcomponents'
$steps += New-Step 6 '第 6 步：PathSystem 每帧收集有限数量的重算请求' 'PathSystem / 主线程收集' @'
<div class='label'>谁需要重算</div><p>系统遍历带有 <code>EnemyTag + SinglePlayerAStarMeleeTag</code> 的实体，并排除死亡和网络敌人。每只敌人减少自己的 <code>RepathTimer</code>；没有路径、目标格变化或计时器到期时，才会成为请求。</p>
<div class='label'>为什么限制 8 个</div><p><code>MaxRequestsPerFrame=8</code> 把工作摊开。超过预算的敌人不会丢失，只是保持计时器到期，下一帧继续排队。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs' 35 128) '#src-singleplayerastarpathsystem'
$steps += New-Step 7 '第 7 步：确定目标格，远程敌人会停在攻击距离' 'PathSystem / GetTargetCell' @'
<div class='label'>普通近战和 Boss</div><p>没有 <code>RangedEnemyData</code> 的实体直接使用玩家所在格子。A* 会让它们绕到玩家附近，接触攻击系统仍然照常判断碰撞。</p>
<div class='label'>远程敌人</div><p>远程敌人不应该钻进玩家身体。代码沿“敌人指向玩家”的反方向，把目标点放在 <code>StoppingDistance</code> 处，再转换成目标格。这样路径绕障碍后仍然保持远程攻击距离。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs' 193 218) '#src-singleplayerastarpathsystem'
$steps += New-Step 8 '第 8 步：IJobParallelFor 同时为多只敌人搜索' 'PathSearchJob / Worker 线程' @'
<div class='label'>并行安全的关键</div><p>每个请求对应一个 <code>slot</code>。<code>Costs</code>、<code>CameFrom</code>、<code>Open</code>、<code>Closed</code> 都按 slot 分段，所以敌人 A 写自己的区域，敌人 B 写另一段，不会互相覆盖。</p>
<div class='label'>主线程和 Job 的分工</div><p>主线程只收集实体和目标；Job 负责重活。Job 结束后，<code>state.Dependency</code> 确保下一次读取路径前已经完成，并在依赖完成后释放请求数组。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs' 224 310) '#src-singleplayerastarpathsystem'
$steps += New-Step 9 '第 9 步：A* 搜索 Open、Closed 和最短代价' 'PathSearchJob / TryBuildPath' @'
<div class='label'>每轮循环做什么</div><p>起点先放进 Open；从 Open 找到估价最小的格子；把它放入 Closed；检查周围 8 个邻居。邻居越界、不可走、已经关闭或斜穿墙角，就跳过。</p>
<div class='formula'>f(n) = g(n) + h(n)　　g：已经走过的代价　　h：到目标的估计代价</div>
<div class='label'>为什么能绕障碍</div><p>障碍格不会进入 Open，因此算法只能从其他方向扩展。找到目标后沿 <code>CameFrom</code> 从终点回到起点，再反转并删除同一直线上的冗余点。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs' 311 527) '#src-singleplayerastarpathsystem'
$steps += New-Step 10 '第 10 步：Job 把结果写回 Agent 和路径 Buffer' 'PathSearchJob / Execute' @'
<div class='label'>成功</div><p>路径 Buffer 被填入格子序列，<code>PathIndex=0</code>，<code>HasPath=true</code>。结果数组记录起点、目标和节点数，所以首次成功时能打印“路径已计算”日志。</p>
<div class='label'>失败</div><p>如果起点/目标附近找不到可走格，或搜索超过 <code>MaxSearchIterations=20000</code>，Buffer 会清空，<code>HasPath=false</code>。移动系统会把方向平滑到零，下一次计时器到期再尝试。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs' 250 309) '#src-singleplayerastarpathsystem'
$steps += New-Step 11 '第 11 步：AStarMove 消费 waypoint，但不直接操作物理' 'SinglePlayerAStarMoveSystem' @'
<div class='label'>移动系统的职责</div><p>系统读取当前 <code>PathIndex</code> 的格子中心，计算敌人到 waypoint 的水平向量。距离小于 <code>0.35</code> 米就切换下一个节点；方向使用指数插值，避免每次转弯都产生硬拐。</p>
<div class='label'>真正的速度在哪里</div><p>它只写 <code>CharacterMoveDirection</code>。已有的 <code>CharacterMoveSystem</code> 会把这个方向乘以 <code>CharacterMoveSpeed</code>，写入 <code>PhysicsVelocity</code> 并处理旋转。A* 因此没有复制一套移动代码。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarMoveSystem.cs' 1 83) '#src-singleplayerastarmovesystem'
$steps += New-Step 12 '第 12 步：旧直线追踪系统为什么不会覆盖 A*' 'Authoring 查询过滤' @'
<div class='label'>普通近战 Baker</div><p><code>EnemyAuthoring.Baker</code> 添加 <code>EnemyTag</code> 和 <code>SinglePlayerAStarMeleeTag</code>。这让实体进入 A* 查询，同时让旧的 <code>EnemyMoveToPlayerJob</code> 用 <code>WithNone(SinglePlayerAStarMeleeTag)</code> 排除它。</p>
<div class='label'>远程和 Boss</div><p>它们也带 A* 标记，但保留各自的攻击数据、停止距离和冷却。联机敌人没有单机查询所需的组合，网络快照仍然是唯一位置来源。</p>
'@ (Convert-Code 'Assets/Scripts/Authoring/EnemyAuthoring/EnemyAuthoring.cs' 32 61) '#src-enemyauthoring'
$steps += New-Step 13 '第 13 步：死亡、联机和单机边界' '查询过滤 / 状态边界' @'
<div class='label'>死亡敌人</div><p>A* 路径和移动查询都使用 <code>WithNone&lt;CharacterDead&gt;</code>。死亡后不会继续请求路径，也不会继续写移动方向；原有死亡表现、攻击和掉落流程保持不变。</p>
<div class='label'>联机敌人</div><p>单机系统同时排除 <code>NetworkEnemyTag</code>。所以单机 A* 不会和网络敌人快照发生“两个系统抢位置”的问题。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs' 67 89) '#src-singleplayerastarpathsystem'
$steps += New-Step 14 '第 14 步：打开轨迹开关，观察系统实际走的路径' 'DebugView / Presentation' @'
<div class='label'>使用方式</div><p>把 <code>SinglePlayerAStarDebugView</code> 挂在 GameScene 中、SubScene 外的 Navigation 对象上。勾选 Inspector 的 <code>Show Paths</code> 后，Presentation 系统会为单机敌人创建 LineRenderer，并从敌人当前位置画到剩余 waypoint。</p>
<div class='label'>为什么它不会改变玩法</div><p>调试系统只读 Agent 和路径 Buffer，只操作 GameObject 的线条，不写路径、不写方向、不参与 A*。关闭开关后线条隐藏，寻路仍然继续。</p>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarDebugView.cs' 1 43) '#src-singleplayerastardebugview'
$steps += New-Step 15 '第 15 步：把一只敌人按时间顺序跑一遍' '逐帧执行示例' @'
<div class='trace'><b>t0：实体生成。</b> Baker 已经准备好 Tag、Agent 和路径 Buffer。</div><div class='trace'><b>t1：网格就绪。</b> GridState 的 Blob 提供 Walkable 查询。</div><div class='trace'><b>t2：收集请求。</b> PathSystem 将世界坐标变成 StartCell/TargetCell。</div><div class='trace'><b>t3：Job 搜索。</b> Open 扩展，障碍格被跳过，CameFrom 记录来源。</div><div class='trace'><b>t4：结果写回。</b> Buffer 有了路径，Agent.HasPath=true。</div><div class='trace'><b>t5 以后：移动。</b> AStarMove 写方向，CharacterMove 写速度；每 1 秒或目标格变化时重新规划。</div>
<div class='good'><b>对应日志：</b><code>网格已生成</code> 代表地图层完成；<code>路径已计算</code> 代表 Job 已写回一条路线。两者都不是每帧打印。</div>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs' 43 128) '#src-singleplayerastarpathsystem'
$steps += New-Step 16 '第 16 步：调参和验收' '开发者检查清单' @'
<div class='grid'><div class='card'><b>精度</b><p><code>CellSize</code> 越小越精确，但网格和搜索成本越高。</p></div><div class='card'><b>频率</b><p><code>RepathInterval=1f</code> 控制单只敌人的最短重算间隔。</p></div><div class='card'><b>预算</b><p><code>MaxRequestsPerFrame=8</code> 控制每帧并行请求数量。</p></div></div>
<div class='label'>验收顺序</div><p>进入单机后确认网格日志；在障碍旁生成近战、远程和 Boss；打开 Show Paths 检查线条不穿越不可走区；关闭开关确认敌人仍移动；退出并重进 PlayMode，确认没有调试线引用失效错误。</p>
<div class='caution'><b>当前限制：</b>网格是静态点采样，还没有按敌人半径膨胀障碍，也不会自动重烘焙运行时动态障碍。这是后续优化方向，不影响当前单机静态地图寻路。</div>
'@ (Convert-Code 'Assets/Scripts/SinglePlayer/Navigation/SinglePlayerAStarPathSystem.cs' 17 22) '#src-singleplayerastarpathsystem'

$nav = for ($index = 0; $index -lt $steps.Count; $index++) {
    $title = ([regex]::Match($steps[$index], '<h2>(.*?)</h2>')).Groups[1].Value
    "<button class='nav-step' data-step='$index' onclick='go($index)'><span>$($index + 1)</span>$title</button>"
}
$fullSources = foreach ($relativePath in $sourcePaths) {
    $slug = Get-Slug $relativePath
    $shortSlug = Get-Slug ((Split-Path $relativePath -Leaf) -replace '\.cs$', '')
    "<details class='source' id='src-$shortSlug'><summary>$relativePath</summary><p class='source-note'>完整文件，行号与当前工作区一致。建议先阅读上面的对应步骤。</p>$(Convert-Code $relativePath 1 0)</details>"
}

$html = @"
<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>单机 ECS 敌人 A* 寻路完整流程</title>
<style>
:root{--bg:#0c1118;--panel:#141d28;--panel2:#192534;--line:#2b3b4d;--text:#e8eef5;--muted:#9eb0c3;--blue:#62b1ff;--green:#6ee7b7;--orange:#ffc978;--red:#ff8b8b}*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.7 system-ui,'Microsoft YaHei',sans-serif}header{padding:30px 5vw;border-bottom:1px solid var(--line);background:#101923}header h1{margin:0 0 8px;font-size:28px}header p{max-width:1100px;color:var(--muted);margin:0}.layout{display:grid;grid-template-columns:310px minmax(0,1fr);max-width:1700px;margin:auto}.sidebar{position:sticky;top:0;height:100vh;overflow:auto;padding:22px 16px;border-right:1px solid var(--line);background:#101923}.sidebar h3{margin:0 0 12px;color:var(--blue)}.nav-step{display:flex;gap:9px;width:100%;border:0;border-left:3px solid transparent;background:none;color:var(--muted);text-align:left;padding:8px 7px;cursor:pointer}.nav-step span{min-width:24px;color:var(--blue)}.nav-step.active{background:var(--panel2);border-left-color:var(--blue);color:var(--text)}.nav-step.done span{color:var(--green)}main{padding:30px 4vw}.progress{height:8px;background:#253342;border-radius:4px;margin:0 0 24px}.progress i{display:block;height:100%;width:0;background:var(--blue);border-radius:4px;transition:.2s}.flow-step{display:none;margin-bottom:38px}.flow-step.active{display:block}.step-head{display:flex;gap:15px;align-items:center}.step-number{display:grid;place-items:center;width:45px;height:45px;border-radius:50%;background:var(--blue);color:#07111b;font-weight:800;font-size:20px}.step-head h2{margin:0;font-size:24px}.actor{color:var(--green);font-size:13px}.step-grid{display:grid;grid-template-columns:minmax(280px,.85fr) minmax(420px,1.35fr);gap:18px;margin-top:18px}.lesson,.code-panel,.source,.card,.trace{background:var(--panel);border:1px solid var(--line);border-radius:8px}.lesson{padding:20px}.label{color:var(--orange);font-weight:700;margin-top:12px}.label:first-child{margin-top:0}.lesson p{color:var(--muted)}.question,.caution,.note,.good{padding:12px 14px;margin-top:16px;border-left:3px solid var(--blue);background:#10202d}.caution{border-left-color:var(--orange)}.good{border-left-color:var(--green);background:#152b21}button{border:1px solid #3a89bd;background:#163b58;color:var(--text);padding:9px 13px;border-radius:5px;cursor:pointer;margin-top:18px}.code-panel{overflow:hidden}.code-title{display:flex;justify-content:space-between;gap:12px;padding:11px 14px;border-bottom:1px solid var(--line);color:var(--muted);font-size:13px}.code-title a{color:var(--blue);overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.code{margin:0;padding:12px;overflow:auto;max-height:570px;background:#0a0f15;font:12px/1.6 Consolas,monospace}.code-line{display:block;min-height:1.6em}.code-line:hover{background:rgba(98,177,255,.18)}.line-no{display:inline-block;width:45px;color:#607489;text-align:right;margin-right:15px;user-select:none}.line-text{white-space:pre}.flow-controls{display:flex;justify-content:space-between;align-items:center;gap:12px;margin:22px 0}.flow-controls button{margin:0}.hint{color:var(--muted);font-size:13px}.flow{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin:17px 0}.flow span{background:var(--panel2);border:1px solid #41647d;border-radius:6px;padding:8px 11px}.flow b{color:var(--orange)}.formula{font:16px/1.7 Consolas,monospace;text-align:center;color:#ffe0a1;background:#101923;padding:12px;border:1px solid var(--line);border-radius:6px;margin:12px 0}.trace{padding:12px 14px;margin:8px 0;border-left:3px solid var(--blue)}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:10px}.card{padding:12px}.card b{color:var(--green)}.card p{color:var(--muted);margin:5px 0}.sources{margin-top:42px}.sources h2{font-size:22px}.source{margin:8px 0;overflow:hidden}.source summary{cursor:pointer;padding:12px 15px;color:var(--blue);font-weight:700}.source-note{padding:0 14px 8px;color:var(--muted)}.source .code{max-height:700px}.footer{border-top:1px solid var(--line);margin-top:42px;padding-top:18px;color:var(--muted)}@media(max-width:920px){.layout{display:block}.sidebar{position:static;height:auto;border-right:0;border-bottom:1px solid var(--line)}.step-grid{grid-template-columns:1fr}.nav-step{display:inline-flex;width:auto;margin:3px}.sidebar nav{display:flex;flex-wrap:wrap}main{padding:24px 14px}}
</style></head><body><header><h1>单机 ECS 敌人 A* 寻路：从地图到每一帧移动</h1><p>按左侧步骤逐页阅读。每页左侧是人话解释，右侧是真实源码片段和行号；最后可以展开所有完整文件。教程严格按当前工作区代码生成，不用脱离项目的伪代码。</p></header><div class='layout'><aside class='sidebar'><h3>执行步骤</h3><nav>$($nav -join ([Environment]::NewLine))</nav><p class='hint'>← / → 切换步骤。绿色编号表示已标记理解。</p></aside><main><div class='progress'><i id='bar'></i></div><div id='steps'>$($steps -join ([Environment]::NewLine))</div><section class='sources'><h2>完整源码：按文件展开</h2><p class='hint'>这些是本教程引用的全部真实文件。代码块中的行号来自生成 HTML 时的工作区文件。</p>$($fullSources -join ([Environment]::NewLine))</section><footer class='footer'>本页由 <code>Doc/GenerateSinglePlayerAStarGuide.ps1</code> 生成。修改寻路代码后重新运行该脚本即可更新。</footer></main></div><script>
const total=$($steps.Count),key='single-player-astar-guide-done';let current=0;const done=JSON.parse(localStorage.getItem(key)||'{}');
function render(){document.querySelectorAll('.flow-step').forEach((e,i)=>e.classList.toggle('active',i===current));document.querySelectorAll('.nav-step').forEach((e,i)=>e.classList.toggle('active',i===current));document.querySelectorAll('.total-steps').forEach(e=>e.textContent=total);document.getElementById('bar').style.width=((current+1)/total*100)+'%';location.hash='step-'+current}
function go(i){current=Math.max(0,Math.min(total-1,i));render()}function next(){go(current+1)}function prev(){go(current-1)}function markDone(i){done[i]=true;localStorage.setItem(key,JSON.stringify(done));document.querySelector('.nav-step[data-step="'+i+'"]').classList.add('done')}
document.addEventListener('keydown',e=>{if(e.key==='ArrowRight')next();if(e.key==='ArrowLeft')prev()});const hash=location.hash.match(/step-(\d+)/);if(hash)current=Math.min(total-1,Number(hash[1]));Object.keys(done).forEach(i=>{const n=document.querySelector('.nav-step[data-step="'+i+'"]');if(n)n.classList.add('done')});render();
</script></body></html>
"@

[System.IO.File]::WriteAllText($output, $html, [System.Text.UTF8Encoding]::new($false))
Write-Output "Generated: $output ($($steps.Count) steps, $($sourcePaths.Count) source files)"
