using Fantasy.Entitas;
using Fantasy.Network;

namespace Fantasy;

/// <summary>
/// 房间注册表的业务操作。
/// 放在 Hotfix 中，使后续房间规则调整可以与消息处理器一起迭代，而数据实体保持在 Entity 程序集中。
/// </summary>
public static class RoomManagerComponentExtensions
{
        // 通过 this RoomManagerComponent manager 给 RoomManagerComponent 扩展方法。
    /// <summary>
    /// 为尚未加入任何房间的 Session 创建一个房间，并将该 Session 登记为房主。
    /// 此方法只在服务端消息处理线程调用；所有身份都从 Session 取得，不接收客户端声称的 RoomPlayerId 或 RoomId。
    /// </summary>
    /// <param name="self">当前 Gate Scene 持有的房间注册表。</param>
    /// <param name="session">发出创建请求的已连接客户端会话。</param>
    /// <param name="roomName">已完成校验与去首尾空白的房间名称。</param>
    /// <param name="maxPlayerCount">已由创建 Handler 校验过范围的最大人数。</param>
    /// <param name="room">创建成功时返回的权威房间；失败时为 null。</param>
    /// <returns>若当前 Session 已在其他房间，返回 false；否则返回 true。</returns>
    public static bool TryCreateRoom(this RoomManagerComponent self, Session session, string roomName,
        int maxPlayerCount, out Room room)
    {
        if (self.RoomIdsBySessionId.ContainsKey(session.Id))
        {
            room = null!;
            return false;
        }
        
        room = CreateWaitingRoom(self, roomName, maxPlayerCount);
        var owner = CreateMember(self, session);
        
        //这个owner.Id应该是Entity.Create时自动赋值给他的这是该框架底层封装的
        room.OwnerRoomPlayerId = owner.Id;
        room.Members.Add(owner.Id, owner);
        //将创建的房间加入房间管理的列表
        self.Rooms.Add(room.Id, room);
        //将创建的房间加入可以通过对应玩家的网络链接查询的表
        self.RoomIdsBySessionId.Add(session.Id, room.Id);
        return true;
    }

    /// <summary>
    /// 将当前 Session 加入指定房间，并由 Fantasy 创建一个新的 RoomPlayer 作为临时 RoomPlayerId。
    /// 此方法只在服务端消息处理线程调用，且只有所有检查通过后才会写入房间成员和 Session 索引。
    /// </summary>
    /// <param name="self">当前 Gate Scene 持有的房间注册表。</param>
    /// <param name="session">发出加入请求的客户端会话。</param>
    /// <param name="roomId">客户端请求加入的目标 RoomId。</param>
    /// <param name="room">成功时返回目标房间；失败时为 null。</param>
    /// <param name="player">成功时返回新创建的房间成员；失败时为 null。</param>
    /// <param name="errorCode">失败时返回要写入 RPC 响应的业务错误码；成功时为 0。</param>
    /// <returns>加入成功返回 true；房间不存在、已满或 Session 已在房间中时返回 false。</returns>
    public static bool TryJoinRoom(this RoomManagerComponent self,Session session,long roomId,out Room room,out RoomPlayer player,
        out uint errorCode)
    {
        room = null!;
        player = null!;
        errorCode = 0;
        
        //根据请求加入的玩家的网络session查询能否通过它找到网络房间，如果有那么它肯定早就在房间里了
        if (self.RoomIdsBySessionId.ContainsKey(session.Id))
        {
            errorCode = RoomErrorCode.AlreadyInRoom;
            return false;
        }

        if (!self.Rooms.TryGetValue(roomId, out room!))
        {
            errorCode = RoomErrorCode.RoomNotFound;
            return false;
        }

        // GameScene 加载由 Playing 状态触发；进入该状态后不再接收新成员。
        if (room.State == Room.PlayingState)
        {
            errorCode = RoomErrorCode.AlreadyStarted;
            room = null!;
            return false;
        }

        if (room.Members.Count >= room.MaxPlayerCount)
        {
            errorCode = RoomErrorCode.RoomFull;
            room = null!;
            return false;
        }

        player = CreateMember(self, session);

        room.Members.Add(player.Id, player);
        self.RoomIdsBySessionId.Add(session.Id, room.Id);
        return true;
    }

    /// <summary>
    /// 初始化一个新创建的房间成员实体。
    /// Entity 对象可能来自 Fantasy 对象池，所以不能只依赖 RoomPlayer 字段声明处的默认值。
    /// </summary>
    /// <param name="player">刚从 Entity 池中取得的房间成员实体。</param>
    /// <param name="session">当前成员对应的网络连接。</param>
    private static void ResetRoomPlayer(RoomPlayer player, Session session)
    {
        player.Session = session;
        player.SessionId = session.Id;
        player.UserName = OnlineAccountRegistry.TryGetUserName(session.Id, out var userName)
            ? userName
            : string.Empty;
        player.IsReady = false;
        player.CharacterId = string.Empty;
        player.WeaponId = string.Empty;
        player.IsLoadoutReady = false;
        player.IsRestartReady = false;
        player.ResetSettlementState();
        player.Gold = 0;
        player.MoveSpeed = MovementConstants.PlayerMoveSpeed;
        player.PickupRange = 2f;
        player.PickupSpeed = 5f;
        player.PositionX = 0f;
        player.PositionY = 0f;
        player.PositionZ = 0f;
        player.MaxHp = PlayerHealthConstants.MaxHp;
        player.CurrentHp = player.MaxHp;
        player.IsDead = false;
        player.RespawnTicksRemaining = 0;
        player.LastProcessedInputTick = -1;
        player.InputMoveX = 0f;
        player.InputMoveZ = 0f;
        player.LastReceivedInputTick = -1;
        player.LastEnemyHitSequence = 0;
    }

    /// <summary>从对象池取出房间后，恢复创建大厅所需的最小初始状态。</summary>
    private static Room CreateWaitingRoom(RoomManagerComponent self, string roomName, int maxPlayerCount)
    {
        var room = Entity.Create<Room>(self.Scene);
        room.State = Room.WaitingState;
        room.Name = roomName;
        room.MaxPlayerCount = maxPlayerCount;
        room.OwnerRoomPlayerId = 0;
        room.Members.Clear();
        RoomDamageSimulation.Clear(room);
        room.UpgradePhase = 0;
        room.UpgradeWaveNumber = 0;
        room.ShopPhase = 0;
        room.ShopWaveNumber = 0;
        return room;
    }

    /// <summary>统一创建并重置房间成员，避免创建房间和加入房间走出不同的对象池初始化规则。</summary>
    private static RoomPlayer CreateMember(RoomManagerComponent self, Session session)
    {
        var player = Entity.Create<RoomPlayer>(self.Scene);
        ResetRoomPlayer(player, session);
        return player;
    }

    /// <summary>
    /// 更新当前 Session 对应成员的准备状态。
    /// 先通过 Session 索引定位房间，再在房间成员中确认具体的 RoomPlayer，避免客户端通过消息内容修改其他玩家。
    /// </summary>
    /// <param name="self">当前 Gate Scene 持有的房间注册表。</param>
    /// <param name="session">发送准备状态消息的客户端会话。</param>
    /// <param name="isReady">服务器要写入的准备状态。</param>
    /// <param name="room">成功时返回成员所在房间；失败时为 null。</param>
    /// <param name="player">成功时返回当前 Session 对应的成员；失败时为 null。</param>
    /// <returns>找到有效房间成员并完成更新时返回 true。</returns>
    public static bool TrySetReady(this RoomManagerComponent self, Session session, bool isReady,
        out Room room,
        out RoomPlayer player)
    {
        room = null!;
        player = null!;
        
        //获取RoomId并根据RoomId找出房间
        if (!self.TryGetRoomPlayer(session, out room, out player))
        {
            return false;
        }

        // 大厅准备和角色选择准备是两套不同的状态。进入选择阶段后不能再用旧消息
        // 改写大厅准备，以免迟到的数据包影响新的阶段。
        if (room.State != Room.WaitingState)
        {
            room = null!;
            player = null!;
            return false;
        }

        // 只有通过 Session 反查到的成员才能改变自己的准备状态。
        player.IsReady = isReady;
        return true;
    }

    /// <summary>
    /// 通过当前网络 Session 找到它在房间中的权威成员。
    /// 客户端发送的输入、离开和其他操作都应使用这个入口确认操作者身份。
    /// </summary>
    /// <param name="self">当前 Gate Scene 的房间注册表。</param>
    /// <param name="session">发送消息的网络连接。</param>
    /// <param name="room">成功时返回 Session 所在房间。</param>
    /// <param name="player">成功时返回 Session 对应的房间成员。</param>
    /// <returns>找到有效房间和成员时返回 true。</returns>
    public static bool TryGetRoomPlayer(this RoomManagerComponent self, Session session,
        out Room room, out RoomPlayer player)
    {
        room = null!;
        player = null!;

        if (!self.RoomIdsBySessionId.TryGetValue(session.Id, out var roomId) ||
            !self.Rooms.TryGetValue(roomId, out room!))
        {
            return false;
        }

        foreach (var member in room.Members.Values)
        {
            if (member.SessionId == session.Id)
            {
                player = member;
                return true;
            }
        }

        room = null!;
        return false;
    }

    /// <summary>
    /// 校验当前 Session 是否有权推进所在房间。
    /// 大厅阶段推进到角色选择；选择阶段则由房主确认自己的配置并启动正式对局。
    /// 房间和玩家身份全部由 Session 反查，客户端不能通过请求参数伪造房主或 RoomId。
    /// </summary>
    /// <param name="self">当前 Gate Scene 的房间注册表。</param>
    /// <param name="session">发起开始请求的网络连接。</param>
    /// <param name="room">成功时返回当前房间。</param>
    /// <param name="errorCode">失败时返回客户端可理解的业务错误码。</param>
    /// <returns>所有校验通过并完成状态切换时返回 true。</returns>
    public static bool TryAdvanceRoom(this RoomManagerComponent self, Session session,
        out Room room, out uint errorCode)
    {
        room = null!;
        errorCode = 0;
        
        // 根据请求 Session 反查房间和成员，避免重复维护一套查找逻辑。
        if (!self.TryGetRoomPlayer(session, out room, out var currentPlayer))
        {
            errorCode = RoomErrorCode.NotInRoom;
            room = null!;
            return false;
        }
        
        //如果申请开始游戏的人不是房主 也直接返回
        if (currentPlayer.Id != room.OwnerRoomPlayerId)
        {
            errorCode = RoomErrorCode.NotOwner;
            room = null!;
            return false;
        }
        
        //房间已处于游戏开始状态的话直接返回
        if (room.State >= Room.PlayingState)
        {
            errorCode = RoomErrorCode.AlreadyStarted;
            return false;
        }
        
        if (room.State == Room.WaitingState)
        {
            // 大厅阶段只有普通成员需要准备。房主没有准备按钮，开始时由本次 Start 请求
            // 同时证明他仍在线且有权推进房间；单人房间因此可以直接进入角色选择。
            foreach (var member in room.Members.Values)
            {
                if (member.Id != room.OwnerRoomPlayerId && !member.IsReady)
                {
                    errorCode = RoomErrorCode.NotAllReady;
                    room = null!;
                    return false;
                }
            }

            room.State = Room.SelectingState;
            ResetLoadouts(room);
            return true;
        }

        if (room.State != Room.SelectingState)
        {
            errorCode = RoomErrorCode.NotSelecting;
            room = null!;
            return false;
        }

        // 房主不需要额外点击“准备”。只要他已完成选择且所有其他成员均已确认，
        // 这一次开始点击会原子地把房主标记为已确认并切换到 Playing。
        if (!LoadoutCatalog.IsValid(currentPlayer.CharacterId, currentPlayer.WeaponId))
        {
            errorCode = RoomErrorCode.LoadoutNotSelected;
            room = null!;
            return false;
        }

        foreach (var member in room.Members.Values)
        {
            if (!LoadoutCatalog.IsValid(member.CharacterId, member.WeaponId))
            {
                errorCode = RoomErrorCode.LoadoutNotSelected;
                room = null!;
                return false;
            }

            if (member.Id != room.OwnerRoomPlayerId && !member.IsLoadoutReady)
            {
                errorCode = RoomErrorCode.NotAllLoadoutReady;
                room = null!;
                return false;
            }
        }

        // 在切换到 Playing 前加载一次 Luban 波次配置。配置错误是可预期的部署问题，
        // 需要拒绝本次开始，而不能先进入 Playing 再让 Tick 中途抛出异常。
        if (!WaveConfigStore.EnsureLoaded(out var configError))
        {
            errorCode = RoomErrorCode.WaveConfigUnavailable;
            Log.Error($"[Room] Start rejected: wave config unavailable. Error={configError}");
            room = null!;
            return false;
        }

        currentPlayer.IsLoadoutReady = true;
        room.State = Room.PlayingState;
        return true;
    }

    /// <summary>
    /// 写入当前成员已通过服务端目录校验的角色和武器选择。
    /// 成员每次修改配置都必须重新确认，防止“先准备、后偷换配置”。
    /// </summary>
    public static bool TrySelectLoadout(this RoomManagerComponent self, Session session,
        string characterId, string weaponId, out Room room, out RoomPlayer player, out uint errorCode)
    {
        room = null!;
        player = null!;
        errorCode = 0;

        if (!self.TryGetRoomPlayer(session, out room, out player))
        {
            errorCode = RoomErrorCode.NotInRoom;
            return false;
        }

        if (room.State != Room.SelectingState)
        {
            errorCode = RoomErrorCode.NotSelecting;
            room = null!;
            player = null!;
            return false;
        }
        //判断客户端传上来的武器id和角色id是否合法
        if (!LoadoutCatalog.IsValid(characterId, weaponId))
        {
            errorCode = RoomErrorCode.InvalidLoadout;
            room = null!;
            player = null!;
            return false;
        }

        player.CharacterId = characterId;
        player.WeaponId = weaponId;
        player.IsLoadoutReady = false;
        return true;
    }

    /// <summary>更新当前成员的角色选择准备状态，身份始终由 Session 反查。</summary>
    public static bool TrySetLoadoutReady(this RoomManagerComponent self, Session session, bool isReady,
        out Room room, out RoomPlayer player, out uint errorCode)
    {
        room = null!;
        player = null!;
        errorCode = 0;

        if (!self.TryGetRoomPlayer(session, out room, out player))
        {
            errorCode = RoomErrorCode.NotInRoom;
            return false;
        }

        if (room.State != Room.SelectingState)
        {
            errorCode = RoomErrorCode.NotSelecting;
            return false;
        }

        if (isReady && !LoadoutCatalog.IsValid(player.CharacterId, player.WeaponId))
        {
            errorCode = RoomErrorCode.LoadoutNotSelected;
            return false;
        }

        player.IsLoadoutReady = isReady;
        return true;
    }

    /// <summary>进入角色选择时清除上一局对象池可能遗留的配置和确认状态。</summary>
    private static void ResetLoadouts(Room room)
    {
        foreach (var member in room.Members.Values)
        {
            member.CharacterId = string.Empty;
            member.WeaponId = string.Empty;
            member.Weapons.Clear();
            member.IsLoadoutReady = false;
            member.ResetSettlementState();
        }
    }

    /// <summary>
    /// 记录一名成员的重新开始确认；全员确认后重置同一个房间的对局。
    /// 角色和武器配置会保留，玩家生命、位置、输入和 Wave 进度会恢复到新一局初始状态。
    /// </summary>
    public static bool TryRestartRoom(this RoomManagerComponent self, Session session,
        out Room room, out RoomPlayer player, out bool restarted)
    {
        room = null!;
        player = null!;
        restarted = false;

        if (!self.TryGetRoomPlayer(session, out room, out player))
        {
            return false;
        }

        if (room.State != Room.PlayingState || room.WaveState == Room.WavePlayingState)
        {
            room = null!;
            player = null!;
            return false;
        }

        player.IsRestartReady = true;
        foreach (var member in room.Members.Values)
        {
            if (!member.IsRestartReady)
            {
                return true;
            }
        }

        foreach (var member in room.Members.Values)
        {
            member.IsRestartReady = false;
            member.PositionX = 0f;
            member.PositionY = 0f;
            member.PositionZ = 0f;
            member.MaxHp = PlayerHealthConstants.MaxHp;
            member.CurrentHp = member.MaxHp;
            member.IsDead = false;
            member.RespawnTicksRemaining = 0;
            member.LastProcessedInputTick = -1;
            member.InputMoveX = 0f;
            member.InputMoveZ = 0f;
            member.LastReceivedInputTick = -1;
            // 成长、金币、武器和结算状态统一由下方 Start → ResetRoom 恢复。
        }

        // Wave 模块会清理敌人并将波次恢复到第 1 波；同时确保统一服务端时钟仍在运行。
        // 重新开始需要恢复玩家输入/位置快照循环；敌人随后由同一时钟按 3 Tick 分频执行。
        PlayerMovementSimulationRunner.StartFixedTick(self);
        EnemySimulationRunner.Start(self, room);
        restarted = true;
        Log.Info($"[Room] Restarted: RoomId={room.Id}, Players={room.Members.Count}");
        return true;
    }

    /// <summary>
    /// 移除一个 Session 所属房间成员。
    /// 主动离开与断线清理都复用这条路径，避免两种入口出现不同的房主移交、空房销毁或循环停止规则。
    /// </summary>
    /// <param name="self">当前 Gate Scene 的房间注册表。</param>
    /// <param name="sessionId">正在销毁的 Fantasy Session 的 ID。</param>
    /// <param name="remainingRoom">
    /// 清理后仍存在的房间；若该成员是最后一人，房间会被销毁并返回 null。
    /// </param>
    /// <param name="removedRoomId">本次清理前成员所在的房间 ID。</param>
    /// <param name="removedRoomPlayerId">被清理成员的临时 RoomPlayerId。</param>
    /// <returns>确实找到并移除了一个房间成员时返回 true。</returns>
    public static bool TryRemoveRoomMember(this RoomManagerComponent self, long sessionId,
        out Room? remainingRoom,
        out long removedRoomId,
        out long removedRoomPlayerId)
    {
        remainingRoom = null;
        removedRoomId = 0;
        removedRoomPlayerId = 0;

        // 先移除 Session 索引，使同一 Session 的重复销毁通知变成无副作用操作。
        if (!self.RoomIdsBySessionId.Remove(sessionId, out var roomId))
        {
            return false;
        }

        removedRoomId = roomId;
        if (!self.Rooms.TryGetValue(roomId, out var room))
        {
            return false;
        }

        RoomPlayer? disconnectedPlayer = null;
        foreach (var member in room.Members.Values)
        {
            if (member.SessionId == sessionId)
            {
                disconnectedPlayer = member;
                break;
            }
        }

        if (disconnectedPlayer == null)
        {
            return false;
        }

        removedRoomPlayerId = disconnectedPlayer.Id;
        room.Members.Remove(disconnectedPlayer.Id);
        disconnectedPlayer.Dispose();

        // 最后一名成员离开意味着这个临时房间已经没有存在意义，连同 Room 实体一起释放。
        if (room.Members.Count == 0)
        {
            self.Rooms.Remove(room.Id);
            // 房间销毁前先释放服务端 Enemy Entity，避免下一次对象池复用时残留上一局敌人。
            EnemySimulationRunner.ClearRoomEnemies(room);
            EnemySimulationRunner.ClearRoomLoot(room);
            room.Dispose();
            return true;
        }

        // 若房主断线，选择现存成员成为新的临时房主，避免等待状态的房间永久无法开始。
        if (room.OwnerRoomPlayerId == removedRoomPlayerId)
        {
            foreach (var member in room.Members.Values)
            {
                room.OwnerRoomPlayerId = member.Id;
                break;
            }
        }

        remainingRoom = room;
        return true;
    }
}
