$ErrorActionPreference = 'Stop'

# 这个脚本只生成学习文档，不参与 Unity 或服务端运行时。
# 每次源码行号变化后重新执行，HTML 中的行号链接会自动跟着更新。
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $PSScriptRoot 'NetworkLoadoutGuide.html'

function Encode([string]$value) {
    return [System.Net.WebUtility]::HtmlEncode($value)
}

function Slug([string]$path) {
    $value = $path -replace '[^A-Za-z0-9]+', '-'
    return $value.Trim('-').ToLowerInvariant()
}

$sourceFiles = @(
    'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs',
    'Assets/Scripts/SelectSlot/CharacterSelectSlot.cs',
    'Assets/Scripts/SelectSlot/WeaponSelectSlot.cs',
    'Assets/Scripts/SinglePlayer/SinglePlayerSelectionState.cs',
    'Assets/Scripts/FantasyNetScripts/Room/RoomPanel.cs',
    'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs',
    'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs',
    'Assets/Scripts/FantasyNetScripts/Scene/MyScenenManager.cs',
    'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs',
    'Assets/Scripts/Authoring/PlayerAuthoring/PlayerAuthoring.cs',
    'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs',
    'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs',
    'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto',
    'ECSSurvioursServer/Server/Entity/Room/Room.cs',
    'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs',
    'ECSSurvioursServer/Server/Hotfix/CharacterSelection/LoadoutCatalog.cs',
    'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SetLoadoutReadyMessageHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/Room/C2G_StartRoomRequestHandler.cs',
    'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs',
    'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs'
)

function SourceLines([string]$path) {
    $full = Join-Path $root ($path -replace '/', '\')
    if (-not (Test-Path -LiteralPath $full)) { throw "Missing source file: $path" }
    return @(Get-Content -LiteralPath $full)
}

function CodeBlock([string]$path) {
    $id = Slug $path
    $lines = SourceLines $path
    $builder = [System.Text.StringBuilder]::new()
    for ($index = 0; $index -lt $lines.Count; $index++) {
        $number = $index + 1
        $null = $builder.Append('<span class="line" id="' + $id + '-line-' + $number + '"><span class="no">' + $number + '</span><span class="txt">' + (Encode $lines[$index]) + "</span></span>`n")
    }
    return '<pre class="code"><code>' + $builder.ToString() + '</code></pre>'
}

function Ref([string]$path, [int]$line, [string]$label) {
    return '<a class="ref" href="#' + (Slug $path) + '-line-' + $line + '">' + (Encode ($label + '  L' + $line)) + '</a>'
}

function SourceDetails([string]$path, [string]$role, [string]$why) {
    return '<details class="source"><summary>' + (Encode $path) + '</summary><p class="source-note"><b>作用：</b>' + (Encode $role) + '<br><b>阅读时要问：</b>' + (Encode $why) + '</p>' + (CodeBlock $path) + '</details>'
}

$css = @'
:root{--bg:#0c1118;--panel:#131c28;--panel2:#182536;--ink:#e8eef6;--muted:#aab9c9;--line:#2b3b50;--cyan:#69d8ff;--green:#7ee2a8;--amber:#ffd479;--pink:#ff9fbe;--code:#0a0f15}*{box-sizing:border-box}body{margin:0;background:linear-gradient(135deg,#0c1118,#101a27 52%,#0d151f);color:var(--ink);font:15px/1.75 system-ui,-apple-system,"Segoe UI","Microsoft YaHei",sans-serif}main{max-width:1360px;margin:0 auto;padding:32px 24px 80px}h1{font-size:34px;line-height:1.2;margin:0 0 12px;color:white}h2{font-size:25px;margin:42px 0 12px;color:var(--cyan);border-bottom:1px solid var(--line);padding-bottom:7px}h3{font-size:19px;margin:28px 0 8px;color:var(--amber)}p{margin:9px 0;color:var(--muted)}strong,b{color:var(--ink)}a{color:var(--cyan)}.lead{font-size:18px;max-width:1000px}.tag,.ref{display:inline-block;border:1px solid #3b6380;background:#12293a;border-radius:4px;padding:0 5px;text-decoration:none}.nav{position:sticky;top:0;z-index:5;background:#0d151fe8;backdrop-filter:blur(10px);border:1px solid var(--line);padding:12px;margin:20px 0;display:flex;flex-wrap:wrap;gap:7px}.nav a{font-size:13px;padding:4px 8px;border-radius:4px;background:#172331;text-decoration:none}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px}.card,.trace,.note,.warning,.data{background:var(--panel);border:1px solid var(--line);border-radius:8px;padding:14px}.card b{display:block;color:var(--green);margin-bottom:4px}.flow{display:flex;flex-wrap:wrap;align-items:center;gap:7px;margin:14px 0}.flow .box{background:var(--panel2);border:1px solid #3d566e;border-radius:6px;padding:9px 11px}.arrow{color:var(--pink);font-size:20px}.trace{margin:14px 0;border-left:4px solid var(--cyan)}.trace .step-title{color:var(--green);font-weight:700;font-size:17px}.trace .why{color:var(--amber)}.trace .when{color:var(--muted)}table{border-collapse:collapse;width:100%;margin:12px 0;background:var(--panel)}th,td{border:1px solid var(--line);padding:8px 10px;text-align:left;vertical-align:top}th{color:var(--amber);background:#172332}.warning{border-color:#7b5b37;background:#2a2116}.note{border-color:#346b72;background:#12252b}.source{margin:12px 0;background:#111a25;border:1px solid var(--line);border-radius:7px;scroll-margin-top:70px}.source summary{cursor:pointer;padding:11px 13px;color:var(--cyan);font-weight:700}.source-note{padding:0 13px 8px}.code{margin:0;overflow:auto;max-height:640px;background:var(--code);border-top:1px solid var(--line);padding:10px 0;font:12px/1.55 ui-monospace,SFMono-Regular,Consolas,"Cascadia Code",monospace}.line{display:block;min-width:max-content;padding-right:18px}.line:target{background:#3d3519;box-shadow:inset 4px 0 var(--amber)}.no{display:inline-block;width:52px;text-align:right;padding-right:14px;color:#60748a;user-select:none;border-right:1px solid #1c2b3b;margin-right:12px}.txt{color:#d8e1eb}.small{font-size:13px;color:var(--muted)}.kpi{font-size:28px;color:var(--green);font-weight:700}.footer{margin-top:42px;border-top:1px solid var(--line);padding-top:18px;color:var(--muted)}
'@

$nav = '<nav class="nav"><a href="#map">总图</a><a href="#ids">ID 与数据</a><a href="#single">单机</a><a href="#lobby">联机大厅</a><a href="#select">选择阶段</a><a href="#server">服务端</a><a href="#broadcast">广播</a><a href="#ecs">ECS</a><a href="#remote">远端武器</a><a href="#source">完整源码</a></nav>'

$html = @"
<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Network Loadout Guide - 逐行执行版</title><style>$css</style></head><body><main>
<h1>V1 角色与武器选择：从按钮点击到 ECS 玩家的逐行执行全流程</h1>
<p class="lead">这份文档不是 API 摘要，而是一份“跟着程序单步调试”的学习材料。所有源码都从当前工作区生成，并带有真实行号。点击任意 <span class="tag">文件 L数字</span> 会跳到对应代码行；打开“完整源码”可以从第一行读到最后一行。</p>
<div class="warning"><b>先建立一个边界：</b>角色选择不是“客户端把一个 Prefab 发给服务器”。客户端只提交两个稳定字符串 ID；服务器验证并保存 ID；服务器广播 ID；每个客户端再用本地已经烘焙的 ID→ECS 预制体映射生成实体。服务器不读取 Unity 的 ScriptableObject，客户端也不把最终位置或伤害交给服务器以外的地方决定。</div>
$nav
<section id="map"><h2>1. 总图：一次联机开始游戏的真实调用链</h2>
<p>下面的箭头不是概念图，而是这次功能在工程中的主要跳转顺序。左边是 Unity 客户端，中央是 Fantasy 协议边界，右边是服务端权威状态，最后回到客户端 ECS。</p>
<div class="flow"><div class="box">Unity UI Button</div><div class="arrow">→</div><div class="box">CharacterAndWeaponSelectPanel</div><div class="arrow">→</div><div class="box">Session.C2G_SelectLoadoutRequest()</div><div class="arrow">→</div><div class="box">Fantasy 序列化/发送</div><div class="arrow">→</div><div class="box">C2G_SelectLoadoutRequestHandler</div><div class="arrow">→</div><div class="box">RoomPlayer.CharacterId / WeaponId</div><div class="arrow">→</div><div class="box">G2C_RoomStateMessage 广播</div><div class="arrow">→</div><div class="box">NetworkManager 快照</div><div class="arrow">→</div><div class="box">ECS Buffer</div><div class="arrow">→</div><div class="box">PlayerSpawnSystem / RemoteWeaponDisplaySystem</div></div>
<table><tr><th>阶段</th><th>谁拥有权威</th><th>传递的东西</th><th>不应该传递的东西</th></tr><tr><td>UI 选择</td><td>客户端暂存</td><td>列表下标 → 稳定 ID</td><td>GameObject 引用、ScriptableObject 引用</td></tr><tr><td>提交配置</td><td>服务端验证</td><td>CharacterId、WeaponId</td><td>客户端计算出的伤害或最终位置</td></tr><tr><td>广播</td><td>服务端保存的 RoomPlayer</td><td>RoomPlayerState 快照</td><td>Session、Entity、引用类型对象</td></tr><tr><td>生成表现</td><td>各客户端本地 ECS</td><td>按 ID 查找本地烘焙预制体</td><td>让远端武器带攻击逻辑</td></tr></table>
<div class="grid"><div class="card"><span class="kpi">0</span><br>客户端直接决定的服务端权威状态</div><div class="card"><span class="kpi">2</span><br>选择配置的稳定 ID：角色 + 武器</div><div class="card"><span class="kpi">1</span><br>服务端验证入口：LoadoutCatalog.IsValid</div><div class="card"><span class="kpi">N</span><br>每个客户端按自己的资源映射生成 N 个 ECS 实体</div></div></section>

<section id="ids"><h2>2. 先看数据：列表下标、稳定 ID、ECS Entity 不是一回事</h2>
<p>选择面板里的 <code>selectedCharacter</code> 和 <code>selectedWeapon</code> 只是当前客户端列表下标。真正进入网络协议的是 <code>PlayerAuthoring.CharacterId</code> 和 <code>WeaponDefinition.WeaponId</code>。它们必须稳定，因为两个客户端的资源排列顺序不保证一致。</p>
<div class="trace"><div class="step-title">2.1 UI 点击先得到“第几个”</div><p>面板在 <b>CharacterAndWeaponSelectPanel</b> 的 <code>SelectCharacter</code>/<code>SelectWeapon</code> 中保存下标，并刷新每个 Slot 的选中框。Slot 只负责把点击回调交还给面板，不发送网络。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 98 'SelectCharacter')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 107 'SelectWeapon')、$(Ref 'Assets/Scripts/SelectSlot/CharacterSelectSlot.cs' 39 'Slot 点击')。</p></div>
<div class="trace"><div class="step-title">2.2 提交前把下标换成稳定字符串</div><p><code>TryGetLoadout</code> 读取角色的 <code>CharacterId</code> 和武器卡引用的 <code>WeaponId</code>。这一步是网络边界前的最后一次客户端本地转换。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 167 'TryGetLoadout')。</p></div>
<div class="trace"><div class="step-title">2.3 协议字段定义这两个字符串</div><p>协议没有定义“角色列表第 0 个”或“Prefab 路径”，只定义 <code>string CharacterId</code>、<code>string WeaponId</code>。导出器根据 proto 生成 C# 消息和 Session 扩展方法。</p><p>入口：$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 96 'C2G_SelectLoadoutRequest')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 104 'G2C_SelectLoadoutResponse')。</p></div></section>

<section id="single"><h2>3. 单机路径：没有网络往返，但仍复用相同的稳定选择概念</h2>
<p>单机不创建 RoomPlayer，也不调用 Fantasy Session。选择完成后，面板把“角色下标 + 武器 ID”写入一个进程内临时状态；进入 GameScene 后，ECS 读取这个状态决定本地玩家。这里的临时状态只跨场景，不是账号数据，也不是网络协议。</p>
<div class="trace"><div class="step-title">3.1 进入选择面板时重置默认选择</div><p>非联机时 <code>OnEnable</code> 调用 <code>SinglePlayerSelectionState.Reset</code>，随后 <code>BuildOptions</code> 动态创建 Slot，并默认选中第一个有效角色和第一个有效武器。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 50 'OnEnable')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 66 'BuildOptions')、$(Ref 'Assets/Scripts/SinglePlayer/SinglePlayerSelectionState.cs' 17 'Reset')。</p></div>
<div class="trace"><div class="step-title">3.2 点击单机开始：保存并加载 GameScene</div><p>按钮事件进入 <code>OnStartClicked</code>。它调用 <code>SinglePlayerSelectionState.Save</code>，隐藏选择面板，再调用场景管理器加载 GameScene；这里没有 RPC。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 116 'OnStartClicked')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 127 'Save')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 129 'LoadGameSceneAsync')。</p></div>
<div class="trace"><div class="step-title">3.3 GameScene 的 ECS 读取选择结果</div><p>玩家生成系统仍然负责把角色预制体实例化为 ECS Entity；玩家预制体的 Baker 负责把初始武器 SO 转换为组件。单机选择状态在当前工程中是“选择 UI 与旧单机入口之间的桥”，后续可以继续把角色下标改成 CharacterId，以便和联机完全同构。</p><p>入口：$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 380 'PlayerSpawnSystem')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerAuthoring.cs' 85 'PlayerAuthoring Baker')。</p></div></section>

<section id="lobby"><h2>4. 联机大厅到角色选择：房主的第一次“开始”不是进入游戏</h2>
<p>联机房间有三个服务端状态：<code>0 Waiting</code>、<code>1 Selecting</code>、<code>2 Playing</code>。大厅房主第一次点击开始，只做 <code>Waiting → Selecting</code>；进入选择阶段后，成员选择角色/武器并准备；房主第二次点击开始才做 <code>Selecting → Playing</code>。</p>
<div class="trace"><div class="step-title">4.1 房间面板把按钮绑定到 Fantasy 请求</div><p><code>RoomPanel.Start</code> 将 Unity Button 绑定到 <code>CreateRoom</code>、<code>JoinRoom</code>、<code>Ready</code>、<code>StartRoom</code>。按钮事件本身不直接修改服务端对象。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Room/RoomPanel.cs' 37 'RoomPanel.Start')、$(Ref 'Assets/Scripts/FantasyNetScripts/Room/RoomPanel.cs' 48 '按钮监听')。</p></div>
<div class="trace"><div class="step-title">4.2 房间创建/加入后保存身份</div><p>创建或加入的 RPC 响应返回 <code>RoomId</code> 和当前连接的临时 <code>RoomPlayerId</code>。RoomPanel 调用网络管理器的 <code>SetIdentity</code>；之后客户端不自己生成这两个 ID。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Room/RoomPanel.cs' 65 'CreateRoom RPC')、$(Ref 'Assets/Scripts/FantasyNetScripts/Room/RoomPanel.cs' 105 'JoinRoom RPC')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 237 'SetIdentity')。</p></div>
<div class="trace"><div class="step-title">4.3 房主点击大厅开始</div><p><code>RoomPanel.StartRoom</code> 调用生成的 <code>session.C2G_StartRoomRequest()</code>。请求没有 RoomId 字段，因为服务端应该从 Session 反查操作者和房间。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Room/RoomPanel.cs' 122 'StartRoom')、$(Ref 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' 81 'C2G_StartRoomRequest')。</p></div>
<div class="trace"><div class="step-title">4.4 服务端第一次状态切换</div><p>Handler 调用 <code>TryAdvanceRoom</code>。当状态是 Waiting 且大厅成员满足准备条件时，服务端将 <code>room.State</code> 写成 Selecting，并清空上一局 loadout。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/C2G_StartRoomRequestHandler.cs' 29 'TryAdvanceRoom')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 237 'Waiting 分支')、$(Ref 'ECSSurvioursServer/Server/Entity/Room/Room.cs' 14 'SelectingState')。</p></div>
<div class="trace"><div class="step-title">4.5 广播驱动双方切换场景</div><p>服务端调用 <code>RoomStateBroadcastHelper.Broadcast</code> 给每个有效 Session 发一份房间公开快照。客户端 Handler 校验 Session、RoomId、RoomPlayerId 后保存网络快照；RoomPanel 看到 RoomState=1，隐藏大厅并加载 CharacterSelectScene。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' 15 'Broadcast')、$(Ref 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' 17 '客户端 Handler')、$(Ref 'Assets/Scripts/FantasyNetScripts/Room/RoomPanel.cs' 184 'Selecting 场景切换')。</p></div></section>

<section id="select"><h2>5. 角色选择界面：动态 Slot 到一次提交</h2>
<div class="trace"><div class="step-title">5.1 面板 Awake 找到容器和两个按钮</div><p>面板由 UIManager 动态创建。Awake 通过层级路径找到角色容器、武器容器、BtnStart、BtnReady，并绑定回调。这个阶段只连接 UI，不读取服务器配置。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 40 'Awake')。</p></div>
<div class="trace"><div class="step-title">5.2 BuildOptions 动态创建每个 Slot</div><p>角色列表每项实例化 <code>CharacterSelectSlot</code>，传入 <code>PlayerAuthoring</code>；武器列表每项实例化 <code>WeaponSelectSlot</code>，传入 <code>UpgradeCardDefinition</code>。Slot 的 <code>Setup</code> 把 Sprite/名称写到子节点，并把选中框关闭。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 66 'BuildOptions')、$(Ref 'Assets/Scripts/SelectSlot/CharacterSelectSlot.cs' 17 'Character Slot Setup')、$(Ref 'Assets/Scripts/SelectSlot/WeaponSelectSlot.cs' 17 'Weapon Slot Setup')。</p></div>
<div class="trace"><div class="step-title">5.3 点击 Slot 只改变面板选择</div><p>Unity EventSystem 调用 Slot 的 <code>OnPointerClick</code>，Slot 通过 Action 回调给面板；面板更新 selected 下标并调用所有 Slot 的 <code>SetSelected</code>。到这里仍没有网络发送。</p><p>入口：$(Ref 'Assets/Scripts/SelectSlot/CharacterSelectSlot.cs' 39 'OnPointerClick')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 98 'SelectCharacter')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 107 'SelectWeapon')。</p></div>
<div class="trace"><div class="step-title">5.4 普通成员点击准备</div><p>成员按钮进入 <code>SubmitLoadoutAndReady</code>：先通过 <code>TryGetLoadout</code> 得到 ID，再调用 RPC。只有服务端返回 ErrorCode=0 后，客户端才发送 <code>C2G_SetLoadoutReadyMessage(true)</code>。因此“本地按钮变亮”不等于服务端已准备，最终状态要等广播。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 132 'OnReadyClicked')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 176 'SubmitLoadoutAndReady')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 188 '选择 RPC')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 195 '准备消息')。</p></div>
<div class="trace"><div class="step-title">5.5 房主点击开始</div><p>房主进入 <code>SubmitLoadoutAndStart</code>，顺序固定为：选择 RPC → 检查响应 → 开始 RPC。服务端会把房主这次开始点击视为“房主确认自己的 loadout + 请求开始”。</p><p>入口：$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 204 'SubmitLoadoutAndStart')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 215 '房主选择 RPC')、$(Ref 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' 222 '房主开始 RPC')。</p></div></section>

<section id="server"><h2>6. 服务端：Session → RoomPlayer → 白名单 → 状态</h2>
<p>服务端是权威端。它不相信客户端传来的 RoomPlayerId，也不相信客户端传来的任意角色/武器字符串。Fantasy Handler 通过当前 Session 找到服务端自己的 RoomPlayer，然后再修改它。</p>
<div class="trace"><div class="step-title">6.1 Handler 取得当前 Scene 的 RoomManagerComponent</div><p>Fantasy 根据消息类型把网络包路由到生成的 Handler。Handler 的第一步是 <code>session.Scene.GetComponent&lt;RoomManagerComponent&gt;()</code>，得到保存房间字典的 ECS 组件。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' 14 '取 RoomManager')。</p></div>
<div class="trace"><div class="step-title">6.2 TrySelectLoadout 从 Session 反查成员</div><p>扩展方法先调用 <code>TryGetRoomPlayer</code>，通过 SessionId 找房间和成员；再确认房间处于 Selecting；最后调用 <code>LoadoutCatalog.IsValid</code> 验证组合。验证成功才写入 RoomPlayer 的 CharacterId、WeaponId，并把 IsLoadoutReady 清为 false。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 297 'TrySelectLoadout')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 304 'Session 反查')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 318 '白名单')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 326 '写入成员')。</p></div>
<div class="trace"><div class="step-title">6.3 RPC Response 与广播是两条不同消息</div><p>选择 RPC 的 response 只回答“这一次请求成功了吗、服务器接受的 ID 是什么”；随后 Broadcast 给所有成员，包含所有人的 RoomPlayerState。不要把 RPC response 当成全房间同步。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' 24 '填 response')、$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' 26 'reply')、$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' 27 '广播')。</p></div>
<div class="trace"><div class="step-title">6.4 成员准备只写 IsLoadoutReady</div><p>准备 Handler 调用 <code>TrySetLoadoutReady</code>。准备为 true 时再次验证当前成员已选合法 loadout；成功后写入 IsLoadoutReady 并广播。换武器会先把它自动取消准备，因此不能“准备后偷换”。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SetLoadoutReadyMessageHandler.cs' 14 'TrySetLoadoutReady')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 352 '准备前验证')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 358 '写入准备')。</p></div>
<div class="trace"><div class="step-title">6.5 房主开始的最终校验</div><p>第二次 Start 请求仍由 <code>TryAdvanceRoom</code> 处理。它确认请求者是房主、每个成员的 CharacterId/WeaponId 合法、除房主外所有人 IsLoadoutReady=true；最后把房主标记为 ready 并把 Room.State 写成 Playing。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 255 'Selecting 分支')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 271 '遍历成员')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 288 '房主确认')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 289 'Playing')。</p></div></section>

<section id="broadcast"><h2>7. 广播：服务端对象如何变成客户端可保存的纯数据</h2>
<p><code>Room</code> 和 <code>RoomPlayer</code> 是服务端实体；客户端不能拿到它们的引用。Broadcast 为每个有效 Session 创建一份对象池消息，把服务端字段复制成协议字段，发送后消息由 Fantasy 回收。</p>
<div class="trace"><div class="step-title">7.1 逐成员创建一份消息</div><p>Broadcast 先创建 G2C_RoomStateMessage，再填 RoomId/RoomName/MaxPlayerCount/RoomState，然后为每个成员创建 RoomPlayerState，复制 CharacterId、WeaponId、IsLoadoutReady。</p><p>入口：$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' 17 '生成公开状态')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' 28 '创建消息')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' 34 '创建成员状态')、$(Ref 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' 40 '复制选择数据')。</p></div>
<div class="trace"><div class="step-title">7.2 客户端 Handler 丢弃旧连接和旧房间</div><p>客户端收到广播后，先检查 FantasyNetworkManager 存在，再用 <code>IsCurrentSession</code> 和 <code>IsCurrentRoom</code> 防止上一轮 PlayMode 的迟到消息污染新房间。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' 23 '旧 Session 校验')、$(Ref 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' 32 '旧房间校验')。</p></div>
<div class="trace"><div class="step-title">7.3 NetworkManager 复制快照，脱离对象池消息</div><p><code>SetState</code> 保存阶段，<code>SetMembers</code> 创建客户端自己的 <code>NetworkRoomMemberSnapshot</code> 纯值对象。这样场景切换后仍可使用数据，同时不保存 Fantasy Message 对象引用。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' 41 '写入状态')、$(Ref 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' 42 '写入成员')、$(Ref 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' 288 'SetMembers')。</p></div></section>

<section id="ecs"><h2>8. 最终进入 ECS：从 ID 到本地角色实体</h2>
<p>进入 GameScene 后，SubScene 中的 PlayerSpawnAuthoring Baker 已经把候选角色和武器转换成 ECS Buffer。运行时不是读取 SO，而是读取 Buffer。这样 ECS 世界中的系统可以使用 unmanaged 数据。</p>
<div class="trace"><div class="step-title">8.1 Baker 建立 CharacterId → EntityPrefabReference</div><p>Baker 为生成配置实体添加 PlayerSpawnRequest、PlayerPrefabOption Buffer、PlayerPrefabLoadState Buffer。每个候选预制体读取 PlayerAuthoring.CharacterId，重复或空 ID 会被拒绝。</p><p>入口：$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 108 'Baker.Bake')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 127 '角色 Buffer')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 164 '读取 CharacterId')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 183 '写入映射')。</p></div>
<div class="trace"><div class="step-title">8.2 Baker 把武器 SO 转成 PlayerWeaponOption</div><p>武器卡的 string WeaponId 被转换为 FixedString64Bytes；不同 WeaponDefinition 类型被转换成同一个 ECS 运行时结构，并记录子弹预制体、伤害、冷却、射程等数据。</p><p>入口：$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 141 '武器 Buffer')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 197 'TryBakeWeaponOption')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 206 'WeaponId')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 210 '武器类型')。</p></div>
<div class="trace"><div class="step-title">8.3 PlayerPrefabLoadSystem 异步加载候选预制体</div><p>系统为每个候选角色创建 RequestEntityPrefabLoaded；加载完成后把 PrefabRoot 写回 PlayerPrefabLoadState。这个过程可能跨多帧，所以玩家生成系统在映射未准备好时只等待，不生成半成品。</p><p>入口：$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 255 '加载系统')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 278 '创建加载请求')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 303 '写回 PrefabRoot')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' 331 'TryGetPrefabRoot')。</p></div>
<div class="trace"><div class="step-title">8.4 PlayerAuthoring Baker 把初始武器做成 ECS 组件</div><p>玩家实体实例化时，PlayerAuthoring Baker 根据拖入的 InitialWeaponCard 选择 Straight/Circle/Area 的 ECS 组件。这里是“本地可运行武器”的来源；网络选择同步的是 WeaponId，客户端本地映射到相同的武器配置。</p><p>入口：$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerAuthoring.cs' 52 'Bake')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerAuthoring.cs' 85 'BakeInitialWeapon')、$(Ref 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerAuthoring.cs' 105 '武器类型分支')。</p></div>
<div class="trace"><div class="step-title">8.5 本地和远端分开处理</div><p>本地玩家保留 PlayerTag、输入、攻击组件；远端玩家实例化同一类角色预制体后移除 PlayerTag，添加 RemotePlayerTag，并记录服务端的 RoomPlayerId、CharacterId、WeaponId。这样查询 PlayerTag 的本地系统不会误处理远端玩家。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 126 '实例化远端')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 130 '替换标签')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 134 '写入网络身份')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' 140 '记录武器 ID')。</p></div></section>

<section id="remote"><h2>9. 远端武器：为什么只显示、不攻击</h2>
<p>服务端广播的 WeaponId 只是“这个远端玩家选择了哪把武器”。客户端要把它显示出来，但不应该因为远端武器实体存在就让本地攻击系统生成子弹或造成伤害。</p>
<div class="trace"><div class="step-title">9.1 系统从成员快照读取远端 WeaponId</div><p><code>NetworkRemoteWeaponDisplaySystem</code> 查询带 RemotePlayerTag 的玩家，通过 RoomPlayerId 在 NetworkRoomMember Buffer 找到 WeaponId；若武器 ID 没变且显示实体仍存在，则直接跳过。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 56 '查询远端玩家')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 61 '查成员武器')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 67 '避免重复实例化')。</p></div>
<div class="trace"><div class="step-title">9.2 按 WeaponId 找 ECS 子弹/武器预制体</div><p>系统从 PlayerWeaponOption Buffer 找到同 ID 的 option，再用 option.BulletPrefab 实例化一份本地 ECS 实体。它不从网络包里接收预制体路径。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 74 '查找武器选项')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 89 '实例化显示实体')。</p></div>
<div class="trace"><div class="step-title">9.3 去掉攻击/物理组件，挂到远端玩家</div><p><code>ConfigureDisplayEntity</code> 移除子弹数据、销毁标记和 Physics 组件，只保留 Transform；Parent 让显示跟随远端玩家。加入 LinkedEntityGroup 后，远端玩家清理时显示武器一起销毁。</p><p>入口：$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 144 '配置显示实体')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 152 '移除运行时组件')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 161 'Parent')、$(Ref 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' 213 '生命周期绑定')。</p></div></section>

<section id="mistakes"><h2>10. 初学者最容易误解的 8 个点</h2><div class="grid"><div class="card"><b>1. RPC response 不是全房间广播</b>选择 response 只回复发起者；全员数据在 G2C_RoomStateMessage。</div><div class="card"><b>2. RoomPlayerId 不是账号 ID</b>它是本次服务端房间成员身份，账号系统接入后另行设计。</div><div class="card"><b>3. RoomPlayer 不是客户端 ECS Entity</b>服务端实体保存权威数据；客户端另有自己的 ECS Entity。</div><div class="card"><b>4. ID 不是列表下标</b>下标只属于本地 UI，网络只传稳定 ID。</div><div class="card"><b>5. IsReady 与 IsLoadoutReady 分开</b>大厅准备和角色选择确认是两个阶段。</div><div class="card"><b>6. 客户端不直接把 SO 发给服务器</b>服务器维护 LoadoutCatalog 白名单。</div><div class="card"><b>7. 远端显示武器不是攻击武器</b>远端只保留展示实体，攻击仍由权威流程处理。</div><div class="card"><b>8. ECS 生成可能跨多帧</b>EntityPrefabReference 异步加载完成前，系统应等待映射，而不是强行 Instantiate。</div></div></section>

<section id="source"><h2>11. 完整源码：按调用顺序逐文件阅读</h2><p>以下源码由本 HTML 生成脚本从工作区读取。每一行左侧的数字是真实行号；点击上文的引用会定位到对应行。建议顺序：面板 → 协议 → 服务端 Handler/扩展 → 广播 → NetworkManager → Baker → ECS 生成 → 远端武器。</p>
$(SourceDetails 'Assets/Scripts/UI/CharacterAndWeaponSelectPanel.cs' '角色选择面板：动态创建 Slot、保存本地选择、发送联机 RPC、切换场景。' '点击按钮后，selected 下标在哪一步变成 CharacterId/WeaponId？')
$(SourceDetails 'Assets/Scripts/SelectSlot/CharacterSelectSlot.cs' '角色 Slot：绑定图标/名称，处理 EventSystem 点击。' 'Slot 为什么不直接发送网络消息？')
$(SourceDetails 'Assets/Scripts/SelectSlot/WeaponSelectSlot.cs' '武器 Slot：绑定卡牌显示并回调面板。' '显示名和协议 WeaponId 分别来自哪里？')
$(SourceDetails 'Assets/Scripts/SinglePlayer/SinglePlayerSelectionState.cs' '单机跨场景选择缓存。' '它为什么不是服务端状态？')
$(SourceDetails 'Assets/Scripts/FantasyNetScripts/Room/RoomPanel.cs' '大厅创建/加入/准备/开始，以及状态广播后的场景切换。' '房主第一次 Start 和第二次 Start 的场景结果有什么不同？')
$(SourceDetails 'Assets/Scripts/FantasyNetScripts/Room/G2C_RoomStateMessageHandler.cs' '客户端接收全房间状态广播并转交 NetworkManager/UI。' '为什么要校验旧 Session 和 RoomId？')
$(SourceDetails 'Assets/Scripts/FantasyNetScripts/FantasyNetworkManager.cs' '跨场景持有 Session、身份和纯值网络快照。' '为什么不把 Fantasy Message 对象直接存下来？')
$(SourceDetails 'Assets/Scripts/FantasyNetScripts/Scene/MyScenenManager.cs' '加载 CharacterSelectScene/GameScene 的统一入口。' '为什么场景加载不散落在各个按钮脚本里？')
$(SourceDetails 'ECSSurvioursServer/Tools/NetworkProtocol/Outer/OuterMessage.proto' '网络数据契约；导出器根据它生成消息和 Session 扩展。' '哪些字段是客户端提交的，哪些字段只能由服务器广播？')
$(SourceDetails 'ECSSurvioursServer/Server/Entity/Room/Room.cs' '服务端 Room 实体：状态、成员和本局运行数据。' 'Room.State 为什么是服务端权威？')
$(SourceDetails 'ECSSurvioursServer/Server/Entity/Room/RoomPlayer.cs' '服务端 RoomPlayer 实体：Session 绑定、选择和准备状态。' '为什么要同时保存 SessionId 和 EntityReference？')
$(SourceDetails 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/LoadoutCatalog.cs' '服务端允许的角色/武器 ID 白名单。' '客户端传入任意字符串时由谁拦截？')
$(SourceDetails 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SelectLoadoutRequestHandler.cs' '选择 RPC Handler：验证调用扩展方法、回包、广播。' 'reply 和 Broadcast 的作用有什么不同？')
$(SourceDetails 'ECSSurvioursServer/Server/Hotfix/CharacterSelection/C2G_SetLoadoutReadyMessageHandler.cs' '选择阶段准备消息 Handler。' '为什么准备成功后还要广播？')
$(SourceDetails 'ECSSurvioursServer/Server/Hotfix/Room/C2G_StartRoomRequestHandler.cs' '房主推进房间阶段，并启动 Playing 后的模拟模块。' '它为什么不负责实例化客户端玩家？')
$(SourceDetails 'ECSSurvioursServer/Server/Hotfix/Room/RoomManagerComponentExtensions.cs' 'Session 反查、选择校验、准备校验和 Waiting/Selecting/Playing 状态机。' '服务端怎样防止客户端伪造房主和成员 ID？')
$(SourceDetails 'ECSSurvioursServer/Server/Hotfix/Room/RoomStateBroadcastHelper.cs' '把服务端实体复制成公开协议快照。' '为什么每个 Session 都创建一份消息？')
$(SourceDetails 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerSpawnAuthoring.cs' '角色/武器 Baker、异步预制体加载映射、PlayerSpawnSystem。' 'CharacterId 如何最终映射到 ECS PrefabRoot？')
$(SourceDetails 'Assets/Scripts/Authoring/PlayerAuthoring/PlayerAuthoring.cs' '玩家预制体 Baker，把 InitialWeaponCard 转成攻击组件。' '本地武器的真正 ECS 组件在哪里添加？')
$(SourceDetails 'Assets/Scripts/FantasyNetScripts/Player/NetworkRemotePlayerSpawnSystem.cs' '按网络成员快照生成/清理远端玩家实体。' '为什么远端玩家移除 PlayerTag？')
$(SourceDetails 'Assets/Scripts/FantasyNetScripts/Player/Weapon/NetworkRemoteWeaponDisplaySystem.cs' '按远端 WeaponId 创建纯显示武器实体。' '为什么它移除 Physics 和攻击组件？')
</section>

<section id="test"><h2>12. 按日志验收：你应该观察到什么</h2><table><tr><th>操作</th><th>服务端应有</th><th>客户端应有</th></tr><tr><td>房主大厅开始</td><td>Entered character selection，State=1</td><td>RoomState=1，加载 CharacterSelectScene</td></tr><tr><td>成员提交配置</td><td>Loadout Selected，随后 Ready updated</td><td>RPC ErrorCode=0，收到包含 CharacterId/WeaponId 的广播</td></tr><tr><td>房主未等成员准备就开始</td><td>Start rejected，NotAllLoadoutReady</td><td>仍停留选择场景</td></tr><tr><td>全部成员确认后房主开始</td><td>Started，State=2</td><td>双方收到 Playing，进入 GameScene</td></tr><tr><td>远端武器生成</td><td>不生成客户端 ECS 实体</td><td>按远端 WeaponId 显示，不自动攻击</td></tr></table><div class="note"><b>调试方法：</b>先点击上文引用定位调用点，再在 Unity/服务端断点观察参数。对于异步 RPC，按“发送前 → Handler 入口 → 校验结果 → response → 广播 → 客户端 Handler → ECS 下一帧”顺序看，不要只盯着最后一条日志。</div></section>

<div class="footer">生成时间：$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')。本文件由 Doc/GenerateNetworkLoadoutGuide.ps1 生成；源码以工作区当前版本为准。</div></main></body></html>
"@

[System.IO.File]::WriteAllText($output, $html, [System.Text.UTF8Encoding]::new($false))
Write-Output "Generated $output"
