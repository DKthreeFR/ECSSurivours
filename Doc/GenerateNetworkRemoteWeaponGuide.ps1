$ErrorActionPreference = 'Stop'

# 生成远端玩家武器表现的逐行教程。源码直接从当前工作区读取。
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $PSScriptRoot 'NetworkRemoteWeaponGuide.html'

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
    'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs',
    'Assets/Scripts/SelectSlot/WeaponSelectSlot.cs',
    'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs',
    'Assets/Scripts/FantasyNetScripts/NetworkConnectionState.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs',
    'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs',
    'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs',
    'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs',
    'Assets/Scripts/Authoring/PlayerAuthoring/PlayerAuthoring.cs',
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto',
    'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SetLoadoutReadyMessageHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/CharacterSelection/LoadoutCatalog.cs',
    'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs',
    'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs',
    'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs'
)

$css = @'
:root{--bg:#0c1118;--panel:#131c28;--panel2:#182536;--ink:#e8eef6;--muted:#aab9c9;--line:#2b3b50;--cyan:#69d8ff;--green:#7ee2a8;--amber:#ffd479;--pink:#ff9fbe;--code:#0a0f15}*{box-sizing:border-box}body{margin:0;background:linear-gradient(135deg,#0c1118,#101a27 52%,#0d151f);color:var(--ink);font:15px/1.75 system-ui,-apple-system,"Segoe UI","Microsoft YaHei",sans-serif}main{max-width:1360px;margin:0 auto;padding:32px 24px 80px}h1{font-size:34px;line-height:1.2;margin:0 0 12px;color:#fff}h2{font-size:25px;margin:42px 0 12px;color:var(--cyan);border-bottom:1px solid var(--line);padding-bottom:7px}h3{font-size:19px;margin:28px 0 8px;color:var(--amber)}p{margin:9px 0;color:var(--muted)}strong,b{color:var(--ink)}a{color:var(--cyan)}code,.tag{border:1px solid #3b6380;background:#12293a;border-radius:4px;padding:0 5px}.lead{font-size:18px;max-width:1050px}.nav{position:sticky;top:0;z-index:5;background:#0d151fe8;backdrop-filter:blur(10px);border:1px solid var(--line);padding:12px;margin:20px 0;display:flex;flex-wrap:wrap;gap:7px}.nav a{font-size:13px;padding:4px 8px;border-radius:4px;background:#172331;text-decoration:none}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px}.card,.trace,.note,.warning{background:var(--panel);border:1px solid var(--line);border-radius:8px;padding:14px}.card b{display:block;color:var(--green);margin-bottom:4px}.flow{display:flex;flex-wrap:wrap;align-items:center;gap:7px;margin:14px 0}.flow .box{background:var(--panel2);border:1px solid #3d566e;border-radius:6px;padding:9px 11px}.arrow{color:var(--pink);font-size:20px}.trace{margin:14px 0;border-left:4px solid var(--cyan)}.trace .step-title{color:var(--green);font-weight:700;font-size:17px}table{border-collapse:collapse;width:100%;margin:12px 0;background:var(--panel)}th,td{border:1px solid var(--line);padding:8px 10px;text-align:left;vertical-align:top}th{color:var(--amber);background:#172332}.warning{border-color:#7b5b37;background:#2a2116}.note{border-color:#346b72;background:#12252b}.source{margin:12px 0;background:#111a25;border:1px solid var(--line);border-radius:7px;scroll-margin-top:70px}.source summary{cursor:pointer;padding:11px 13px;color:var(--cyan);font-weight:700}.source-note{padding:0 13px 8px}.code{margin:0;overflow:auto;max-height:640px;background:var(--code);border-top:1px solid var(--line);padding:10px 0;font:12px/1.55 ui-monospace,SFMono-Regular,Consolas,"Cascadia Code",monospace}.line{display:block;min-width:max-content;padding-right:18px}.line:target{background:#3d3519;box-shadow:inset 4px 0 var(--amber)}.no{display:inline-block;width:52px;text-align:right;padding-right:14px;color:#60748a;user-select:none;border-right:1px solid #1c2b3b;margin-right:12px}.txt{color:#d8e1eb}.kpi{font-size:28px;color:var(--green);font-weight:700}.footer{margin-top:42px;border-top:1px solid var(--line);padding-top:18px;color:var(--muted)}
'@

$nav = '<nav class="nav"><a href="#answer">结论</a><a href="#select">选择数据</a><a href="#broadcast">服务端广播</a><a href="#bridge">网络到 ECS</a><a href="#spawn">远端玩家</a><a href="#display">武器显示</a><a href="#lifecycle">生命周期</a><a href="#source">完整源码</a></nav>'

$html = @"
<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Network Remote Weapon Guide</title><style>$css</style></head><body><main>
<h1>远端玩家武器表现同步：从 WeaponId 到客户端 ECS 实体的逐行执行流程</h1>
<p class="lead">本教程只解释“远端玩家选择的武器如何显示在另一端客户端”。它不把武器 Prefab、ScriptableObject 或 Entity 通过网络发送，而是同步一个稳定的 <code>WeaponId</code>，每个客户端在自己的 ECS 资源映射中重新创建显示实体。</p>
<div class="warning"><b>先记住一句话：</b>服务端同步的是“远端玩家选择了哪把武器”；客户端本地完成“这个 WeaponId 对应哪个已烘焙预制体，以及如何把它挂到远端玩家身上”。这和武器实际攻击、伤害计算是两条不同的链路。</div>
$nav
<section id="answer"><h2>1. 直接回答：远端武器到底怎么同步</h2>
<div class="flow"><div class="box">玩家选择 WeaponId</div><div class="arrow">→</div><div class="box">C2G_SelectLoadoutRequest</div><div class="arrow">→</div><div class="box">服务端 RoomPlayer.WeaponId</div><div class="arrow">→</div><div class="box">G2C_RoomStateMessage</div><div class="arrow">→</div><div class="box">NetworkManager.RoomMembers</div><div class="arrow">→</div><div class="box">ECS NetworkRoomMember Buffer</div><div class="arrow">→</div><div class="box">远端玩家 NetworkRemoteWeaponDisplay</div><div class="arrow">→</div><div class="box">PlayerWeaponOption 查找</div><div class="arrow">→</div><div class="box">显示实体 Parent 到远端玩家</div></div>
<table><tr><th>同步内容</th><th>是否通过网络</th><th>由谁决定</th></tr><tr><td><code>WeaponId</code>，例如 CircleBulletWeapon</td><td>是</td><td>客户端选择，服务端白名单确认</td></tr><tr><td>WeaponDefinition SO</td><td>否</td><td>每个客户端本地资源</td></tr><tr><td>武器 ECS Prefab</td><td>否</td><td>每个客户端在 SubScene 中烘焙</td></tr><tr><td>WeaponEntity</td><td>否</td><td>每个客户端本地 ECS 世界独立创建</td></tr><tr><td>实际伤害</td><td>不由表现系统同步</td><td>后续战斗链路由服务端判定</td></tr></table>
<div class="grid"><div class="card"><span class="kpi">1</span><br>网络传输字段：WeaponId</div><div class="card"><span class="kpi">2</span><br>客户端复制层：C# 快照 → ECS Buffer</div><div class="card"><span class="kpi">3</span><br>表现保护：移除攻击/物理/销毁组件</div><div class="card"><span class="kpi">0</span><br>远端武器直接修改服务端 HP 的路径</div></div></section>

<section id="select"><h2>2. 第一段：选择阶段把“我选了什么”变成 WeaponId</h2>
<div class="trace"><div class="step-title">2.1 UI 列表下标只是本地选择状态</div><p>面板用 <code>selectedWeapon</code> 保存当前选中的列表下标。点击 Slot 时只刷新选中框，不发送任何 Prefab 或 SO。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 82 '创建武器 Slot')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 107 'SelectWeapon')、$(Ref 'Assets/Scripts/SelectSlot/WeaponSelectSlot.cs' 39 '点击回调')。</p></div>
<div class="trace"><div class="step-title">2.2 TryGetLoadout 把下标转换成稳定 ID</div><p>提交前，面板从 <code>allWeaponCards[selectedWeapon].WeaponDefinition.WeaponId</code> 读取字符串。网络不使用列表下标，因为两个客户端的列表排序可能不同。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 167 'TryGetLoadout')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 171 '读取 WeaponId')。</p></div>
<div class="trace"><div class="step-title">2.3 选择 RPC 只发送两个字符串</div><p>联机房主或成员调用生成的 <code>session.C2G_SelectLoadoutRequest(characterId, weaponId)</code>。消息中没有 Unity 资源引用。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 188 '成员提交选择')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 215 '房主提交选择')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 96 '选择协议')。</p></div></section>

<section id="broadcast"><h2>3. 第二段：服务端确认并广播 WeaponId</h2>
<div class="trace"><div class="step-title">3.1 Handler 从 Session 找到当前 RoomPlayer</div><p>服务端 Handler 不接受客户端指定 RoomPlayerId，而是使用当前 Fantasy Session 查找服务端自己的房间成员。这样客户端只能修改自己。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' 14 '获取 RoomManager')、$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' 16 '调用选择校验')、$(Ref 'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs' 30 '角色/武器字段')。</p></div>
<div class="trace"><div class="step-title">3.2 LoadoutCatalog 验证组合</div><p>服务端不能读取 Unity SO，因此维护自己的稳定 ID 白名单。角色 ID 和武器 ID 都合法时才把字符串写入 RoomPlayer；改配置会自动取消选择准备。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/LoadoutCatalog.cs' 17 'IsValid')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 318 '校验配置')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 326 '写入 WeaponId')。</p></div>
<div class="trace"><div class="step-title">3.3 Broadcast 把服务端成员字段复制到公开快照</div><p>服务端选择成功后广播 G2C_RoomStateMessage。每个 RoomPlayerState 都包含 RoomPlayerId、CharacterId、WeaponId 和 IsLoadoutReady，所有客户端都能得到所有成员的武器 ID。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' 24 'RPC response')、$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' 27 '触发广播')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' 34 '遍历成员')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' 40 '复制 WeaponId')。</p></div>
<div class="trace"><div class="step-title">3.4 为什么 RPC response 还不够</div><p>选择 RPC response 只回给发起请求的客户端，用来确认这次选择合法；远端玩家的武器需要全房间知道，所以真正的同步来源是 G2C_RoomStateMessage 广播，而不是另一个客户端的 RPC response。</p><p>协议入口：$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 104 '选择响应')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 117 '房间广播')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 141 'WeaponId 字段')。</p></div></section>

<section id="bridge"><h2>4. 第三段：客户端把广播复制成 ECS 可读数据</h2>
<div class="trace"><div class="step-title">4.1 网络 Handler 只保存纯值快照</div><p>G2C_RoomStateMessageHandler 检查当前 Session 和房间，再调用 NetworkManager.SetMembers。它不在网络回调里创建远端玩家或武器实体。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' 17 'Handler')、$(Ref 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' 32 '房间校验')、$(Ref 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' 42 '写入成员')。</p></div>
<div class="trace"><div class="step-title">4.2 NetworkManager.SetMembers 创建 C# 快照</div><p>NetworkManager 从协议 RoomPlayerState 复制出 NetworkRoomMemberSnapshot，包含 WeaponId 字符串。它不保存协议消息对象，也不保存 ECS Entity。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 184 'RoomMembers 属性')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 255 'SetMembers')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 271 '复制 WeaponId')。</p></div>
<div class="trace"><div class="step-title">4.3 FantasyNetworkEcsBridge 复制到 NetworkRoomMember Buffer</div><p>Bridge 每帧把 NetworkManager.RoomMembers 转为 ECS 数据。网络 string 转成 FixedString64Bytes；本地成员通过 RoomPlayerId 标记 IsLocal，远端成员保留自己的 WeaponId。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 93 '读取成员快照')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 107 '成员 Buffer')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 114 '计算 IsLocal')、$(Ref 'Assets/Scripts/FantasyNetworkEcsBridge.cs' 123 '写入 WeaponId')。</p></div>
<div class="trace"><div class="step-title">4.4 ECS Buffer 中的 WeaponId 仍然只是数据</div><p>NetworkRoomMember 不含 Prefab，不含 Session，也不含 WeaponEntity。它只为 ECS 系统提供“这个 RoomPlayerId 选择了哪个稳定武器 ID”。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 116 'NetworkRoomMember')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' 147 '成员调试摘要')。</p></div></section>

<section id="spawn"><h2>5. 第四段：远端玩家生成时保存 WeaponId</h2>
<div class="trace"><div class="step-title">5.1 NetworkRemotePlayerSpawnSystem 遍历成员</div><p>系统只处理 NetworkRoomMember Buffer 中不是本地成员的玩家。它先按 CharacterId 找到已异步加载的角色 PrefabRoot，再实例化远端玩家。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 90 '角色映射')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 105 '成员遍历')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 126 '实例化远端玩家')。</p></div>
<div class="trace"><div class="step-title">5.2 远端玩家移除 PlayerTag，添加 RemotePlayerTag</div><p>PlayerTag 是本地输入、攻击和单例查询的边界。远端玩家移除 PlayerTag 后，添加 RemotePlayerTag，避免远端预制体上的默认武器攻击系统在本地启动。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 128 '标签边界')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 130 '移除 PlayerTag')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 131 '添加 RemotePlayerTag')。</p></div>
<div class="trace"><div class="step-title">5.3 远端根实体记录 RoomPlayerId 和 WeaponId</div><p>生成系统给远端根实体添加 NetworkRoomPlayer 和 NetworkRemoteWeaponDisplay。此时 WeaponEntity 还是 Entity.Null；这里只保存“将来要显示哪把武器”，不在生成玩家的查询里立即创建武器。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 134 '写入远端身份')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 140 '写入 NetworkRemoteWeaponDisplay')。</p></div></section>

<section id="display"><h2>6. 第五段：NetworkRemoteWeaponDisplaySystem 创建纯显示武器</h2>
<div class="trace"><div class="step-title">6.1 系统等待网络房间和武器选项 Buffer</div><p>系统要求 PlayerSpawnRequest 存在，并在 OnUpdate 中取得 NetworkRoomMembersState、NetworkRoomMember Buffer 和 PlayerWeaponOption Buffer。没有这些数据就等待，不创建半成品。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 28 'OnCreate')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 39 '读取状态实体')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 46 '验证 Buffer')。</p></div>
<div class="trace"><div class="step-title">6.2 用 RoomPlayerId 找到远端 WeaponId</div><p>系统查询带 RemotePlayerTag 的远端玩家，从 NetworkRoomMember Buffer 中按 RoomPlayerId 查找 WeaponId。若 WeaponId 没变且 WeaponEntity 仍存在，就跳过，避免每帧重复创建。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 56 '远端查询')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 61 '查 WeaponId')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 67 '重复保护')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 138 'TryGetWeaponId')。</p></div>
<div class="trace"><div class="step-title">6.3 用 WeaponId 查本地 PlayerWeaponOption</div><p>PlayerSpawnAuthoring Baker 已把可选武器卡转换成 PlayerWeaponOption Buffer。显示系统按稳定 ID 找到 option，再取得其中已经烘焙的 BulletPrefab；网络数据本身没有资源路径。</p><p>入口：$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 141 '武器 Buffer')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 206 'WeaponId 烘焙')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 73 '查找 option')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 158 'TryFindWeapon')。</p></div>
<div class="trace"><div class="step-title">6.4 为什么分成查询阶段和创建阶段</div><p>系统第一阶段只收集待创建项，离开 SystemAPI.Query 后才调用 EntityManager.Instantiate。EntityManager.Instantiate 会修改 ECS 结构，不能在查询遍历期间直接创建实体。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 79 '查询阶段')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 82 '记录待创建')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 92 '创建阶段')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 104 '立即实例化')。</p></div>
<div class="trace"><div class="step-title">6.5 远端武器显示实体为什么不能使用 ECB 延迟 Entity</div><p>以前如果使用 <code>ecb.Instantiate</code> 并立即保存返回值，得到的是 Index=-1 的延迟实体；下一帧调用 EntityManager.Exists 就会报错。现在使用立即实例化，并用 IsExistingEntity 先检查 Index。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 102 '真实实体说明')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 132 'IsExistingEntity')。</p></div>
<div class="trace"><div class="step-title">6.6 移除攻击、物理和销毁组件</div><p>ConfigureDisplayEntity 删除 StraightBulletData、CircleBulletData、CircleBulletOrbit、AreaBulletData、DestroyEntityFlag 以及 PhysicsCollider/PhysicsMass/PhysicsVelocity。显示实体保留模型和 Transform，不会被当成真实攻击武器。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 180 'ConfigureDisplayEntity')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 188 '移除运行时组件')。</p></div>
<div class="trace"><div class="step-title">6.7 Parent 和本地偏移让武器跟随远端玩家</div><p>系统给显示实体添加 Parent，Owner 是远端玩家根实体；再根据 Area/Circle/Straight 设置本地偏移和旋转。远端玩家移动时，Transform 层级会带着武器一起移动。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 197 '设置 Parent')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 211 '设置 Transform')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 219 '武器偏移')。</p></div></section>

<section id="lifecycle"><h2>7. 第六段：断线、换房和武器替换如何清理</h2>
<div class="trace"><div class="step-title">7.1 显示武器加入 LinkedEntityGroup</div><p>创建成功后，显示实体被追加到远端玩家的 LinkedEntityGroup。远端玩家根实体被清理时，武器显示实体一起销毁，不留下孤儿武器。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 107 '加入生命周期组')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 242 'AddToLinkedGroup')。</p></div>
<div class="trace"><div class="step-title">7.2 远端玩家退出快照后整体清理</div><p>NetworkRemotePlayerSpawnSystem 发现 RoomPlayerId 不在最新成员快照中，就销毁远端根实体和 LinkedEntityGroup；因此远端武器跟随玩家一起消失。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 65 '清理过期成员')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 83 '销毁远端组')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 188 'DestroyLinkedEntityGroup')。</p></div>
<div class="trace"><div class="step-title">7.3 如果未来运行时换武器</div><p>当前选择阶段结束后通常不会换初始武器，但显示系统保留替换路径：检测到 WeaponId 改变时，排队销毁旧显示实体，立即实例化新显示实体，再更新 NetworkRemoteWeaponDisplay。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 95 '销毁旧实体')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 108 '更新状态')。</p></div></section>

<section id="notcombat"><h2>8. 它和远端武器攻击有什么区别</h2><div class="grid"><div class="card"><b>本教程实现</b>同步选择结果和远端武器外观，让另一端看到对方拿的是什么。</div><div class="card"><b>本教程不实现</b>远端武器在本地自动攻击，也不让显示实体参与本地伤害。</div><div class="card"><b>真实攻击链</b>本地武器命中时提出 EnemyId 意图，服务端验证距离和目标后扣权威 HP。</div><div class="card"><b>未来扩展</b>如果要同步攻击动作，应新增攻击意图/动画状态协议，不应把显示武器重新变成攻击实体。</div></div><p class="note">因此，远端玩家看到的是“外观同步”，不是“远端武器运行同步”。服务端仍然是战斗规则的最终权威端。</p></section>

<section id="check"><h2>9. 测试时按这条顺序观察</h2><table><tr><th>步骤</th><th>应看到的日志/结果</th><th>验证了什么</th></tr><tr><td>两客户端选择不同武器</td><td>服务端 Loadout Selected，广播成员 WeaponId</td><td>服务端保存并广播成功</td></tr><tr><td>进入 GameScene</td><td>Bridge 成员摘要包含 Local/Remote 和 WeaponId</td><td>网络快照进入 ECS Buffer</td></tr><tr><td>远端玩家生成</td><td>远端角色实体出现，NetworkRemoteWeaponDisplay 被添加</td><td>角色身份和武器 ID 已绑定</td></tr><tr><td>武器显示</td><td>另一端看到对应武器，Console 无 Index=-1 异常</td><td>WeaponId → PlayerWeaponOption → 显示实体成功</td></tr><tr><td>移动/断线</td><td>武器跟随远端玩家；远端退出后武器一起消失</td><td>Parent 和 LinkedEntityGroup 生命周期正确</td></tr><tr><td>观察攻击</td><td>远端显示武器不自动产生攻击/本地伤害</td><td>显示实体与战斗实体隔离</td></tr></table></section>

<section id="source"><h2>10. 完整源码：按实际调用顺序逐文件阅读</h2><p>每个折叠块都来自当前工作区，左侧数字是真实行号。推荐顺序：选择面板 → 协议/服务端广播 → 客户端 Handler/NetworkManager → Bridge → Baker → 远端玩家生成 → 远端武器显示。</p>
$(Details 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' '选择角色/武器、提交 WeaponId、房主/成员按钮流程。' 'selectedWeapon 在哪一步变成 WeaponId？')
$(Details 'Assets/Scripts/SelectSlot/WeaponSelectSlot.cs' '武器 Slot 的图标、名称和点击回调。' '为什么 Slot 只回调面板，不发送网络？')
$(Details 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' '角色选择请求、房间广播和 RoomPlayerState.WeaponId 协议契约。' '为什么协议只传字符串，不传 Prefab？')
$(Details 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/LoadoutCatalog.cs' '服务端允许的角色/武器 ID 白名单。' '客户端传入非法 WeaponId 会在哪里被拒绝？')
$(Details 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 'Session 反查成员和保存服务端选择状态的扩展方法。' '为什么客户端不能指定要修改哪一个 RoomPlayer？')
$(Details 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' '选择 RPC 的服务端入口、回包和广播。' 'RPC response 与全房间广播有什么区别？')
$(Details 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SetLoadoutReadyMessageHandler.cs' '选择阶段准备消息。' '为什么选择变更后必须重新准备？')
$(Details 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' '把 RoomPlayer.WeaponId 复制到每个客户端的 RoomPlayerState。' '为什么每个 Session 都创建一份消息？')
$(Details 'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs' '服务端保存角色、武器和选择准备状态。' '服务端实体中的 WeaponId 是谁写入的？')
$(Details 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' '客户端接收房间状态并交给 NetworkManager。' '为什么网络 Handler 不直接生成武器实体？')
$(Details 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' '保存客户端 RoomMembers 纯值快照。' '为什么不能保存对象池消息？')
$(Details 'Assets/Scripts/FantasyNetScripts/NetworkConnectionState.cs' 'NetworkRoomMember 的客户端快照结构和 ECS Buffer 数据定义。' 'WeaponId 如何从 NetworkManager 快照变成 ECS 可读字段？')
$(Details 'Assets/Scripts/FantasyNetScripts/FantasyNetworkEcsBridge.cs' '把 WeaponId 从 C# 快照复制到 ECS NetworkRoomMember Buffer。' 'FixedString 和 string 的边界在哪里？')
$(Details 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' '角色/武器候选列表 Baker 和 PlayerWeaponOption Buffer。' 'WeaponId 如何关联到本地 BulletPrefab？')
$(Details 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerAuthoring.cs' '本地玩家初始武器如何由 SO 烘焙成 ECS 攻击组件。' '为什么远端显示系统不直接复用这些攻击组件？')
$(Details 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' '按 CharacterId 生成远端玩家并保存 WeaponId。' '为什么远端玩家必须移除 PlayerTag？')
$(Details 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' '按 WeaponId 生成纯显示武器、清理运行时组件、Parent 和生命周期。' '为什么需要两阶段创建和立即实例化？')
</section>

<div class="footer">生成时间：$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')。本文件由 Doc/GenerateNetworkRemoteWeaponGuide.ps1 生成；源码以工作区当前版本为准。</div></main></body></html>
"@

[System.IO.File]::WriteAllText($output, $html, [System.Text.UTF8Encoding]::new($false))
Write-Output "Generated $output"
