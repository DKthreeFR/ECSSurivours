# 好友与聊天系统热更新制作方向

## 1. 文档目的

本文件记录 ECSSurviours 第一套正式热更新 Demo 的制作方向。

目标不是一次性把所有游戏代码都做成热更新，而是选择风险低、改动效果直观、已经具备完整联机闭环的好友与聊天系统，验证以下能力：

1. 客户端无需重新安装，就能下载新的 UI 资源。
2. 客户端无需重新安装，就能下载新的 C# 热更新 DLL。
3. 更新后，好友和聊天功能仍能正常通过 Fantasy 与服务端通信。
4. 网络协议、服务端数据和客户端底层连接不因 UI 逻辑更新而失效。

这套 Demo 通过后，后续大厅、房间、商店、卡牌等常规 UI 逻辑可以沿用同一模式逐步迁入热更新程序集。

## 2. Demo 名称与展示目标

建议名称：**好友聊天系统 1.1 热更新 Demo**。

首包中的旧版本保持目前已经验证通过的好友列表、好友申请和聊天收发能力。发布热更新后，用户无需重新安装客户端，重新启动游戏即可看到下列升级：

| 模块 | 首包版本 | 热更新后的 1.1 版本 | 用来证明的能力 |
| --- | --- | --- | --- |
| 好友列表 | 按服务端快照原顺序展示 | 在线好友优先，离线好友排后 | C# UI 逻辑热更新 |
| 好友项 | 显示基础名字和在线状态 | 在线/离线颜色、排序标记 | C# 逻辑 + UI 资源热更新 |
| 聊天功能 | 可以正常收发消息 | 未读消息计数、好友项红点 | C# UI 状态逻辑热更新 |
| 聊天面板 | 打开后展示记录 | 打开目标聊天时清除该好友未读数 | C# UI 交互热更新 |
| 预制体表现 | 当前好友项与聊天气泡样式 | 新的红点节点、在线状态图、聊天气泡样式 | YooAsset 资源热更新 |

不要在第一套 Demo 中加入新的 Fantasy 协议、数据库字段或服务端业务规则。第一轮的重点是验证客户端热更新链路，而不是扩大联机系统的变量。

## 3. 当前项目已有基础

项目目前已经具备进行这套 Demo 的核心基础：

| 已有能力 | 当前位置 | 本次作用 |
| --- | --- | --- |
| YooAsset 初始化、更新、下载 | `Assets/MyHotUpdateKuangJia/GameRuntime/YooAssetManager.cs` | 下载资源包与新 DLL |
| 启动器与 HybridCLR DLL 加载 | `Assets/MyHotUpdateKuangJia/GameRuntime/AssetLauncher.cs` | 读取 Code 包、补充 AOT 元数据、加载 `HotUpdate.dll` |
| HotUpdate 程序集 | `Assets/MyHotUpdateKuangJia/HotUpdate/HotUpdate.asmdef` | 承载可更新的好友/聊天 UI 代码 |
| UI 资源包 | YooAsset `UIPrefab` 包 | 承载面板、好友项、聊天行和图标资源 |
| Fantasy 网络入口 | `Assets/Scripts/FantasyNetScripts/FriendsPart/G2C_*.cs` | 固定接收服务端好友、聊天和邀请消息 |
| 服务端好友与聊天 | `ECSSurvioursServer/Server/Hotfix/FriendsPart` | 保持服务端权威数据和转发逻辑 |

当前 `AssetLauncher` 会根据 `PackageUpdateConfig` 决定是否加载 `Code` 包。文件当前尚未把 `Code` 放入包列表，因此正式开始本 Demo 时，需要先将 Code 包纳入启动更新清单，并保证 `HotUpdate.dll.bytes` 与所需 AOT 元数据被 YooAsset 收集。

## 4. 必须固定在首包的代码

下列内容是整个客户端的底座。第一轮不要移动到 `HotUpdate.dll`，也不要依赖热更新去注册 Fantasy 网络 Handler。

```text
首包 / 固定程序集
├─ AssetLauncher、YooAssetManager
├─ HybridCLR 初始化与 AOT 元数据加载
├─ UIManager 的加载、缓存、关闭基础接口
├─ FantasyNetworkManager 的连接、登录状态和网络数据缓存
├─ Fantasy 协议 .proto 与导出的协议代码
├─ G2C_FriendsSnapshotMessage Handler
├─ G2C_ChatMessage Handler
├─ G2C_InvitedToRoomMessage Handler
└─ ECS、Burst、SubScene、角色、战斗与寻路系统
```

原因：

1. Fantasy 协议与生成代码必须由 `.proto` 导出，不能把它们当普通 UI 脚本随意替换。
2. 网络 Handler 的注册、连接和收包属于运行时基础设施。它们应持续稳定地把服务端消息写入固定的数据桥。
3. ECS/Burst/Authoring 与实体场景烘焙链路不适合作为第一轮 HybridCLR 热更新目标。
4. 即使热更新 DLL 加载失败，固定首包仍应能显示错误、保留基本登录能力，不能让客户端启动失败。

## 5. 适合放进 HotUpdate.dll 的内容

第一批迁移目标只放纯 UI 表现与 UI 交互编排。它们可以读取固定层提供的网络缓存，但不直接承担协议接收与服务端权威结算。

```text
HotUpdate.dll
└─ FriendsPart
   ├─ FriendsPanel
   │  ├─ 在线优先排序
   │  ├─ 好友列表 / 申请列表切换
   │  ├─ 未读消息计数维护
   │  └─ 根据快照重建好友项
   ├─ FriendSingleView
   │  ├─ 在线/离线状态显示
   │  ├─ 未读红点显示
   │  └─ 打开聊天、删除、邀请按钮的界面逻辑
   ├─ FriendsSingleRequest
   │  └─ 接受/拒绝申请的界面逻辑
   ├─ ChatPanel
   │  ├─ 聊天记录渲染
   │  ├─ 打开聊天后清除未读数
   │  └─ 输入、发送、关闭等界面逻辑
   └─ HotUpdateEntry
      └─ 给首包调用的稳定启动入口
```

迁移时的关键原则：首包将“网络消息已经到了”和“当前好友/聊天数据是什么”提供给热更新层；热更新层决定“这些数据如何排序、显示、创建 UI、更新红点”。

## 6. UI 资源热更新内容

以下资源放入 `UIPrefab` 包，作为本次资源热更新部分：

```text
UIPrefab
├─ FriendsPanel
├─ ChatPanel
├─ FriendSinglePrefab
├─ FriendsSingleRequest
├─ MineChatLine
├─ OtherChatLine
├─ 未读红点 Prefab 或 Sprite
├─ 在线/离线状态图标或颜色背景
└─ 更新后的聊天气泡、按钮、面板背景图
```

建议给 `FriendSinglePrefab` 新增这些节点：

```text
FriendSinglePrefab
├─ UsernameText                 已有或继续保留
├─ OnlineStateImage             在线/离线状态的视觉节点
├─ UnreadBadge                  未读红点根节点，默认隐藏
│  └─ UnreadCountText           未读数，超过 99 时显示 99+
├─ TalkButton
├─ DeleteButton
└─ InviteButton
```

这里的节点改动本身就是资源热更新验证点。热更新 DLL 通过明确字段或稳定的节点路径取得它们，不建议在大量业务代码中无约束地 `Find` 任意字符串。

## 7. 固定层与热更新层的数据流

第一轮不新增协议，消息仍按当前路径接收：

```text
服务端 FriendService / Chat Handler
        │
        │ Fantasy 协议消息
        ▼
首包 G2C_*MessageHandler
        │
        │ 写入或更新纯数据缓存
        ▼
首包 FantasyNetworkManager / FriendsDataBridge
        │
        │ 通知数据发生变化
        ▼
HotUpdate.dll 的 FriendsPanel / ChatPanel
        │
        │ 排序、计算未读数、创建或更新 UI
        ▼
UIPrefab 包中的 FriendsPanel、好友项、聊天行
```

推荐为第一轮补一个固定层 `FriendsDataBridge` 或等价的事件入口。它只负责：

1. 接收首包 Handler 已缓存的好友快照、申请快照、聊天消息。
2. 保存可序列化的纯数据，例如 `FriendId`、`Username`、`IsOnline`、`UnreadCount`、聊天记录。
3. 在数据变化时发出稳定事件，例如 `FriendsChanged`、`ChatReceived`。
4. 不创建 UI、不依赖具体好友预制体、不包含排序与动画逻辑。

热更新程序集只订阅这些稳定事件。这样以后改 UI 或改排序时，不会影响 Fantasy 收包链路。

## 8. 未读红点的第一版规则

为了让 Demo 范围明确，第一版未读逻辑只在客户端内存中生效，不写入 MongoDB，也不跨设备同步。

规则：

1. 收到来自好友 A 的消息时，如果当前没有打开 A 的聊天窗口，则 A 的未读数加 1。
2. 收到来自好友 A 的消息时，如果当前正打开 A 的聊天窗口，则直接追加消息，未读数保持 0。
3. 点击 A 的聊天按钮并成功打开 A 的聊天窗口时，A 的未读数清零。
4. 好友列表中 `UnreadCount > 0` 时显示红点；超过 99 显示 `99+`。
5. 游戏重启后未读数清零。这是第一轮 Demo 的预期行为，不是 Bug。

这样不改服务器、不改数据库，也能清楚展示热更新后新增了一个真实可用的 UI 功能。

## 9. 代码热更新的调用方式

当前 `AssetLauncher` 已能加载 `HotUpdate.dll`，但尚未定义项目级稳定入口。正式实现时，建议约定一个明确入口，而不是让首包到处通过反射创建具体 UI 类。

建议约定：

```csharp
public interface IHotUpdateEntry
{
    void Initialize();
}

// HotUpdate.dll 内部的稳定入口。
public sealed class HotUpdateEntry : IHotUpdateEntry
{
    public void Initialize()
    {
        // 注册 FriendsPart 的 UI 扩展、数据事件订阅和面板工厂。
    }
}
```

首包 `AssetLauncher` 在 `Assembly.Load` 成功后，只负责查找并调用这个稳定入口。后续朋友、聊天、商店等功能如何组织，都留在热更新程序集内部演进。

注意：Unity 运行中已经 `Assembly.Load` 的旧 DLL 通常不能安全卸载和替换。因此本项目第一版代码热更新的生效规则应设为：**客户端下载更新后，重启游戏生效**。这依然是正式热更新，因为用户不需要重新下载安装完整客户端。

## 10. 制作阶段

### 阶段 A：先建立可回退的底座

1. 确认 `Code` 包已经在 YooAsset Collector 中收集。
2. 将 `Code` 写入 `PackageUpdateConfig`，使启动器会下载并加载 `HotUpdate.dll`。
3. 确认 `HotUpdate.dll.bytes` 和 AOT 元数据 DLL 都能在 HostPlayMode 被下载。
4. 为 `AssetLauncher` 增加清晰日志：本地版本、远端版本、Code 包下载大小、DLL 加载成功或失败。
5. DLL 加载失败时回退到首包当前好友聊天实现，并给出可读日志；不能阻塞登录和大厅。

验收：不迁移任何好友代码的情况下，客户端可以下载并成功加载一个仅输出版本号的 `HotUpdate.dll`。

### 阶段 B：建立固定数据桥

1. 保持 `G2C_FriendsSnapshotMessageHandler`、`G2C_ChatMessageHandler` 在首包。
2. 将好友快照、好友申请、聊天记录整理为固定的纯数据模型。
3. 新增稳定事件入口，供热更新 UI 层订阅。
4. 保证首包原有好友聊天 UI 仍可工作，作为热更新失败时的回退方案。

验收：两个客户端互加好友、接受申请、收发消息时，固定数据桥日志与当前功能一致。

### 阶段 C：迁移 FriendsPart UI 代码

1. 先迁移 `FriendSingleView`、`FriendsSingleRequest` 这类只依赖 UI 的类。
2. 再迁移 `FriendsPanel` 和 `ChatPanel` 的列表重建、按钮交互、未读显示逻辑。
3. 保留首包中的最小适配层，负责让 `UIManager` 能创建或调用热更新类型。
4. 不迁移网络 Handler、协议代码、`FantasyNetworkManager` 的连接与消息缓存。

验收：加载热更新 DLL 后，两客户端好友申请、接受、聊天与邀请行为与旧版一致。

### 阶段 D：发布 1.1 功能与资源

1. 更新 `FriendSinglePrefab`，加入未读红点和在线状态节点。
2. 更新 `FriendsPanel`、`ChatPanel` 与聊天气泡资源样式。
3. 在热更新 DLL 中加入在线排序、未读计数、清除未读逻辑。
4. 增加热更新版本标识，例如面板角落仅在开发环境显示 `FriendsPart HotUpdate v1.1`。

验收：首包旧界面启动正常；发布远端版本后，重启客户端可自动下载新 UI 与 DLL，并看到在线排序、红点和新样式。

## 11. 发布与验收清单

发布前：

- [ ] `HotUpdate.dll` 由目标 Unity 平台重新编译。
- [ ] 所需 AOT 元数据 DLL 已打入 Code 包。
- [ ] `UIPrefab` 收集了好友、聊天、聊天行和红点资源。
- [ ] DefaultPackage 中的 `PackageUpdateConfig` 包含 `Code`、`UIPrefab`、`Scene`、`Character`。
- [ ] 远端资源目录同时发布 Code 包和 UIPrefab 包的新版本清单与文件。
- [ ] 服务端与 `.proto` 未发生不必要改动。

双客户端验收：

- [ ] 旧客户端首次进入时能下载资源，日志显示 `HotUpdate.dll` 加载成功。
- [ ] A、B 分别登录不同账号，好友列表正确显示在线与离线排序。
- [ ] A 给 B 发消息；B 未打开 A 聊天窗口时，A 的好友项出现未读数。
- [ ] B 打开 A 的聊天窗口后，未读红点和计数清零。
- [ ] A、B 均能看到对方新消息，消息不会串到其他好友会话。
- [ ] 好友申请、接受、删除与房间邀请功能不回归。
- [ ] 网络断开、登录替换、离开房间后，好友面板不会持有旧会话数据。
- [ ] 临时让 Code 包 DLL 不可用时，客户端能记录错误并使用首包回退逻辑，不发生启动崩溃。

## 12. 本轮明确不做的内容

为避免第一轮热更新范围失控，以下内容留到后续版本：

- 不热更新 Fantasy 协议和生成消息代码。
- 不热更新服务器 Hotfix 或 MongoDB 数据结构。
- 不热更新 ECS/Burst、SubScene、Authoring、实体预制体和 A* 寻路。
- 不做聊天记录的数据库持久化、跨设备同步或离线消息。
- 不做真正运行中的 DLL 替换；本轮下载后重启客户端生效。
- 不把所有 UI 一次性迁入 HotUpdate.dll。

## 13. 后续扩展顺序

好友聊天 Demo 验证通过后，按风险从低到高逐步扩展：

```text
1. FriendsPart / Chat UI                    第一套 Demo
2. LobbyPanel、CreateRoomPanel、RoomPanel   大厅和房间 UI
3. SettingPanel、提示弹窗、通用 UI 动画      通用界面表现
4. 属性选择、商店、卡牌展示 UI               服务端权威数据 + 热更新表现
5. 武器、敌人、波次的客户端表现逻辑          需要更严格的回归测试
6. ECS 与战斗核心                           不建议作为常规热更新目标
```

每次只迁移一个模块，并保留固定层数据桥与明确的失败回退路径。这样既能展示热更新能力，也不会因为一次大规模迁移破坏已经完成的 V1 联机闭环。
