using System.Runtime.CompilerServices;
using Fantasy;
using Fantasy.Async;
using Fantasy.Network;
using System.Collections.Generic;
#pragma warning disable CS8618
namespace Fantasy
{
   public static class NetworkProtocolHelper
   {
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_TestMessage(this Session session, C2G_TestMessage C2G_TestMessage_message)
		{
			session.Send(C2G_TestMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_TestMessage(this Session session, string tag)
		{
			using var C2G_TestMessage_message = Fantasy.C2G_TestMessage.Create();
			C2G_TestMessage_message.Tag = tag;
			session.Send(C2G_TestMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_TestResponse> C2G_TestRequest(this Session session, C2G_TestRequest C2G_TestRequest_request)
		{
			return (G2C_TestResponse)await session.Call(C2G_TestRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_TestResponse> C2G_TestRequest(this Session session, string tag)
		{
			using var C2G_TestRequest_request = Fantasy.C2G_TestRequest.Create();
			C2G_TestRequest_request.Tag = tag;
			return (G2C_TestResponse)await session.Call(C2G_TestRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_RegisterResponse> C2G_RegisterRequest(this Session session, C2G_RegisterRequest C2G_RegisterRequest_request)
		{
			return (G2C_RegisterResponse)await session.Call(C2G_RegisterRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_RegisterResponse> C2G_RegisterRequest(this Session session, string userName, string accountName, string password)
		{
			using var C2G_RegisterRequest_request = Fantasy.C2G_RegisterRequest.Create();
			C2G_RegisterRequest_request.UserName = userName;
			C2G_RegisterRequest_request.AccountName = accountName;
			C2G_RegisterRequest_request.Password = password;
			return (G2C_RegisterResponse)await session.Call(C2G_RegisterRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_LoginResponse> C2G_LoginRequest(this Session session, C2G_LoginRequest C2G_LoginRequest_request)
		{
			return (G2C_LoginResponse)await session.Call(C2G_LoginRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_LoginResponse> C2G_LoginRequest(this Session session, string accountName, string password)
		{
			using var C2G_LoginRequest_request = Fantasy.C2G_LoginRequest.Create();
			C2G_LoginRequest_request.AccountName = accountName;
			C2G_LoginRequest_request.Password = password;
			return (G2C_LoginResponse)await session.Call(C2G_LoginRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_AccountReplacedMessage(this Session session, G2C_AccountReplacedMessage G2C_AccountReplacedMessage_message)
		{
			session.Send(G2C_AccountReplacedMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_AccountReplacedMessage(this Session session, string reason)
		{
			using var G2C_AccountReplacedMessage_message = Fantasy.G2C_AccountReplacedMessage.Create();
			G2C_AccountReplacedMessage_message.Reason = reason;
			session.Send(G2C_AccountReplacedMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_FriendsSnapshotResponse> C2G_QueryFriendsRequest(this Session session, C2G_QueryFriendsRequest C2G_QueryFriendsRequest_request)
		{
			return (G2C_FriendsSnapshotResponse)await session.Call(C2G_QueryFriendsRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_FriendsSnapshotResponse> C2G_QueryFriendsRequest(this Session session)
		{
			using var C2G_QueryFriendsRequest_request = Fantasy.C2G_QueryFriendsRequest.Create();
			return (G2C_FriendsSnapshotResponse)await session.Call(C2G_QueryFriendsRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_FriendsSnapshotMessage(this Session session, G2C_FriendsSnapshotMessage G2C_FriendsSnapshotMessage_message)
		{
			session.Send(G2C_FriendsSnapshotMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_FriendsSnapshotMessage(this Session session, List<FriendState> friends, List<FriendRequestState> requests)
		{
			using var G2C_FriendsSnapshotMessage_message = Fantasy.G2C_FriendsSnapshotMessage.Create();
			G2C_FriendsSnapshotMessage_message.Friends = friends;
			G2C_FriendsSnapshotMessage_message.Requests = requests;
			session.Send(G2C_FriendsSnapshotMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_AddFriendResponse> C2G_AddFriendRequest(this Session session, C2G_AddFriendRequest C2G_AddFriendRequest_request)
		{
			return (G2C_AddFriendResponse)await session.Call(C2G_AddFriendRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_AddFriendResponse> C2G_AddFriendRequest(this Session session, long accountId)
		{
			using var C2G_AddFriendRequest_request = Fantasy.C2G_AddFriendRequest.Create();
			C2G_AddFriendRequest_request.AccountId = accountId;
			return (G2C_AddFriendResponse)await session.Call(C2G_AddFriendRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_RespondFriendResponse> C2G_RespondFriendRequest(this Session session, C2G_RespondFriendRequest C2G_RespondFriendRequest_request)
		{
			return (G2C_RespondFriendResponse)await session.Call(C2G_RespondFriendRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_RespondFriendResponse> C2G_RespondFriendRequest(this Session session, long accountId, bool accept)
		{
			using var C2G_RespondFriendRequest_request = Fantasy.C2G_RespondFriendRequest.Create();
			C2G_RespondFriendRequest_request.AccountId = accountId;
			C2G_RespondFriendRequest_request.Accept = accept;
			return (G2C_RespondFriendResponse)await session.Call(C2G_RespondFriendRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_DeleteFriendResponse> C2G_DeleteFriendRequest(this Session session, C2G_DeleteFriendRequest C2G_DeleteFriendRequest_request)
		{
			return (G2C_DeleteFriendResponse)await session.Call(C2G_DeleteFriendRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_DeleteFriendResponse> C2G_DeleteFriendRequest(this Session session, long accountId)
		{
			using var C2G_DeleteFriendRequest_request = Fantasy.C2G_DeleteFriendRequest.Create();
			C2G_DeleteFriendRequest_request.AccountId = accountId;
			return (G2C_DeleteFriendResponse)await session.Call(C2G_DeleteFriendRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_SendChatResponse> C2G_SendChatRequest(this Session session, C2G_SendChatRequest C2G_SendChatRequest_request)
		{
			return (G2C_SendChatResponse)await session.Call(C2G_SendChatRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_SendChatResponse> C2G_SendChatRequest(this Session session, long toAccountId, string content)
		{
			using var C2G_SendChatRequest_request = Fantasy.C2G_SendChatRequest.Create();
			C2G_SendChatRequest_request.ToAccountId = toAccountId;
			C2G_SendChatRequest_request.Content = content;
			return (G2C_SendChatResponse)await session.Call(C2G_SendChatRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_ChatMessage(this Session session, G2C_ChatMessage G2C_ChatMessage_message)
		{
			session.Send(G2C_ChatMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_ChatMessage(this Session session, long fromAccountId, string fromUserName, long toAccountId, string content, long sentAtUnixMs)
		{
			using var G2C_ChatMessage_message = Fantasy.G2C_ChatMessage.Create();
			G2C_ChatMessage_message.FromAccountId = fromAccountId;
			G2C_ChatMessage_message.FromUserName = fromUserName;
			G2C_ChatMessage_message.ToAccountId = toAccountId;
			G2C_ChatMessage_message.Content = content;
			G2C_ChatMessage_message.SentAtUnixMs = sentAtUnixMs;
			session.Send(G2C_ChatMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_InviteFriendRoomResponse> C2G_InviteFriendRoomRequest(this Session session, C2G_InviteFriendRoomRequest C2G_InviteFriendRoomRequest_request)
		{
			return (G2C_InviteFriendRoomResponse)await session.Call(C2G_InviteFriendRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_InviteFriendRoomResponse> C2G_InviteFriendRoomRequest(this Session session, long accountId)
		{
			using var C2G_InviteFriendRoomRequest_request = Fantasy.C2G_InviteFriendRoomRequest.Create();
			C2G_InviteFriendRoomRequest_request.AccountId = accountId;
			return (G2C_InviteFriendRoomResponse)await session.Call(C2G_InviteFriendRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_InvitedToRoomMessage(this Session session, G2C_InvitedToRoomMessage G2C_InvitedToRoomMessage_message)
		{
			session.Send(G2C_InvitedToRoomMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_InvitedToRoomMessage(this Session session, long roomId, long roomPlayerId, string roomName, int maxPlayerCount)
		{
			using var G2C_InvitedToRoomMessage_message = Fantasy.G2C_InvitedToRoomMessage.Create();
			G2C_InvitedToRoomMessage_message.RoomId = roomId;
			G2C_InvitedToRoomMessage_message.RoomPlayerId = roomPlayerId;
			G2C_InvitedToRoomMessage_message.RoomName = roomName;
			G2C_InvitedToRoomMessage_message.MaxPlayerCount = maxPlayerCount;
			session.Send(G2C_InvitedToRoomMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_CreateRoomResponse> C2G_CreateRoomRequest(this Session session, C2G_CreateRoomRequest C2G_CreateRoomRequest_request)
		{
			return (G2C_CreateRoomResponse)await session.Call(C2G_CreateRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_CreateRoomResponse> C2G_CreateRoomRequest(this Session session, string roomName, int maxPlayerCount)
		{
			using var C2G_CreateRoomRequest_request = Fantasy.C2G_CreateRoomRequest.Create();
			C2G_CreateRoomRequest_request.RoomName = roomName;
			C2G_CreateRoomRequest_request.MaxPlayerCount = maxPlayerCount;
			return (G2C_CreateRoomResponse)await session.Call(C2G_CreateRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_JoinRoomResponse> C2G_JoinRoomRequest(this Session session, C2G_JoinRoomRequest C2G_JoinRoomRequest_request)
		{
			return (G2C_JoinRoomResponse)await session.Call(C2G_JoinRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_JoinRoomResponse> C2G_JoinRoomRequest(this Session session, long roomId)
		{
			using var C2G_JoinRoomRequest_request = Fantasy.C2G_JoinRoomRequest.Create();
			C2G_JoinRoomRequest_request.RoomId = roomId;
			return (G2C_JoinRoomResponse)await session.Call(C2G_JoinRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_QueryRoomListResponse> C2G_QueryRoomListRequest(this Session session, C2G_QueryRoomListRequest C2G_QueryRoomListRequest_request)
		{
			return (G2C_QueryRoomListResponse)await session.Call(C2G_QueryRoomListRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_QueryRoomListResponse> C2G_QueryRoomListRequest(this Session session)
		{
			using var C2G_QueryRoomListRequest_request = Fantasy.C2G_QueryRoomListRequest.Create();
			return (G2C_QueryRoomListResponse)await session.Call(C2G_QueryRoomListRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_LeaveRoomResponse> C2G_LeaveRoomRequest(this Session session, C2G_LeaveRoomRequest C2G_LeaveRoomRequest_request)
		{
			return (G2C_LeaveRoomResponse)await session.Call(C2G_LeaveRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_LeaveRoomResponse> C2G_LeaveRoomRequest(this Session session)
		{
			using var C2G_LeaveRoomRequest_request = Fantasy.C2G_LeaveRoomRequest.Create();
			return (G2C_LeaveRoomResponse)await session.Call(C2G_LeaveRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_ReadyMessage(this Session session, C2G_ReadyMessage C2G_ReadyMessage_message)
		{
			session.Send(C2G_ReadyMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_ReadyMessage(this Session session, bool isReady)
		{
			using var C2G_ReadyMessage_message = Fantasy.C2G_ReadyMessage.Create();
			C2G_ReadyMessage_message.IsReady = isReady;
			session.Send(C2G_ReadyMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_StartRoomResponse> C2G_StartRoomRequest(this Session session, C2G_StartRoomRequest C2G_StartRoomRequest_request)
		{
			return (G2C_StartRoomResponse)await session.Call(C2G_StartRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_StartRoomResponse> C2G_StartRoomRequest(this Session session)
		{
			using var C2G_StartRoomRequest_request = Fantasy.C2G_StartRoomRequest.Create();
			return (G2C_StartRoomResponse)await session.Call(C2G_StartRoomRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_SelectLoadoutResponse> C2G_SelectLoadoutRequest(this Session session, C2G_SelectLoadoutRequest C2G_SelectLoadoutRequest_request)
		{
			return (G2C_SelectLoadoutResponse)await session.Call(C2G_SelectLoadoutRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_SelectLoadoutResponse> C2G_SelectLoadoutRequest(this Session session, string characterId, string weaponId)
		{
			using var C2G_SelectLoadoutRequest_request = Fantasy.C2G_SelectLoadoutRequest.Create();
			C2G_SelectLoadoutRequest_request.CharacterId = characterId;
			C2G_SelectLoadoutRequest_request.WeaponId = weaponId;
			return (G2C_SelectLoadoutResponse)await session.Call(C2G_SelectLoadoutRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_SetLoadoutReadyMessage(this Session session, C2G_SetLoadoutReadyMessage C2G_SetLoadoutReadyMessage_message)
		{
			session.Send(C2G_SetLoadoutReadyMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_SetLoadoutReadyMessage(this Session session, bool isReady)
		{
			using var C2G_SetLoadoutReadyMessage_message = Fantasy.C2G_SetLoadoutReadyMessage.Create();
			C2G_SetLoadoutReadyMessage_message.IsReady = isReady;
			session.Send(C2G_SetLoadoutReadyMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_RestartRoomMessage(this Session session, C2G_RestartRoomMessage C2G_RestartRoomMessage_message)
		{
			session.Send(C2G_RestartRoomMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_RestartRoomMessage(this Session session)
		{
			using var message = Fantasy.C2G_RestartRoomMessage.Create();
			session.Send(message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_RoomStateMessage(this Session session, G2C_RoomStateMessage G2C_RoomStateMessage_message)
		{
			session.Send(G2C_RoomStateMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_RoomStateMessage(this Session session, long roomId, string roomName, int maxPlayerCount, int roomState, List<RoomPlayerState> players)
		{
			using var G2C_RoomStateMessage_message = Fantasy.G2C_RoomStateMessage.Create();
			G2C_RoomStateMessage_message.RoomId = roomId;
			G2C_RoomStateMessage_message.RoomName = roomName;
			G2C_RoomStateMessage_message.MaxPlayerCount = maxPlayerCount;
			G2C_RoomStateMessage_message.RoomState = roomState;
			G2C_RoomStateMessage_message.Players = players;
			session.Send(G2C_RoomStateMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_PlayerInputMessage(this Session session, C2G_PlayerInputMessage C2G_PlayerInputMessage_message)
		{
			session.Send(C2G_PlayerInputMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_PlayerInputMessage(this Session session, float moveX, float moveZ, long inputTick)
		{
			using var C2G_PlayerInputMessage_message = Fantasy.C2G_PlayerInputMessage.Create();
			C2G_PlayerInputMessage_message.MoveX = moveX;
			C2G_PlayerInputMessage_message.MoveZ = moveZ;
			C2G_PlayerInputMessage_message.InputTick = inputTick;
			session.Send(C2G_PlayerInputMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_PlayerSnapshotMessage(this Session session, G2C_PlayerSnapshotMessage G2C_PlayerSnapshotMessage_message)
		{
			session.Send(G2C_PlayerSnapshotMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_PlayerSnapshotMessage(this Session session, long roomId, long serverTick, List<PlayerPositionState> players)
		{
			using var G2C_PlayerSnapshotMessage_message = Fantasy.G2C_PlayerSnapshotMessage.Create();
			G2C_PlayerSnapshotMessage_message.RoomId = roomId;
			G2C_PlayerSnapshotMessage_message.ServerTick = serverTick;
			G2C_PlayerSnapshotMessage_message.Players = players;
			session.Send(G2C_PlayerSnapshotMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_EnemySnapshotMessage(this Session session, G2C_EnemySnapshotMessage G2C_EnemySnapshotMessage_message)
		{
			session.Send(G2C_EnemySnapshotMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_EnemySnapshotMessage(this Session session, long roomId, long serverTick, List<EnemyState> enemies, List<EnemyProjectileState> projectiles, List<long> killedEnemyIds)
		{
			using var G2C_EnemySnapshotMessage_message = Fantasy.G2C_EnemySnapshotMessage.Create();
			G2C_EnemySnapshotMessage_message.RoomId = roomId;
			G2C_EnemySnapshotMessage_message.ServerTick = serverTick;
			G2C_EnemySnapshotMessage_message.Enemies = enemies;
			G2C_EnemySnapshotMessage_message.Projectiles = projectiles;
			G2C_EnemySnapshotMessage_message.KilledEnemyIds = killedEnemyIds;
			session.Send(G2C_EnemySnapshotMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_WaveStateMessage(this Session session, G2C_WaveStateMessage G2C_WaveStateMessage_message)
		{
			session.Send(G2C_WaveStateMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_WaveStateMessage(this Session session, long roomId, long serverTick, int waveState, int currentWaveNumber, int remainingEnemies, int remainingSeconds, bool isWaveEnded, bool hasBoss)
		{
			using var G2C_WaveStateMessage_message = Fantasy.G2C_WaveStateMessage.Create();
			G2C_WaveStateMessage_message.RoomId = roomId;
			G2C_WaveStateMessage_message.ServerTick = serverTick;
			G2C_WaveStateMessage_message.WaveState = waveState;
			G2C_WaveStateMessage_message.CurrentWaveNumber = currentWaveNumber;
			G2C_WaveStateMessage_message.RemainingEnemies = remainingEnemies;
			G2C_WaveStateMessage_message.RemainingSeconds = remainingSeconds;
			G2C_WaveStateMessage_message.IsWaveEnded = isWaveEnded;
			G2C_WaveStateMessage_message.HasBoss = hasBoss;
			session.Send(G2C_WaveStateMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_UpgradeStateMessage(this Session session, G2C_UpgradeStateMessage G2C_UpgradeStateMessage_message)
		{
			session.Send(G2C_UpgradeStateMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_UpgradeStateMessage(this Session session, long roomId, int waveNumber, bool isOpen, List<UpgradeCardState> options, int readyPlayers, int totalPlayers, int gold, int refreshCost, int refreshCount)
		{
			using var G2C_UpgradeStateMessage_message = Fantasy.G2C_UpgradeStateMessage.Create();
			G2C_UpgradeStateMessage_message.RoomId = roomId;
			G2C_UpgradeStateMessage_message.WaveNumber = waveNumber;
			G2C_UpgradeStateMessage_message.IsOpen = isOpen;
			G2C_UpgradeStateMessage_message.Options = options;
			G2C_UpgradeStateMessage_message.ReadyPlayers = readyPlayers;
			G2C_UpgradeStateMessage_message.TotalPlayers = totalPlayers;
			G2C_UpgradeStateMessage_message.Gold = gold;
			G2C_UpgradeStateMessage_message.RefreshCost = refreshCost;
			G2C_UpgradeStateMessage_message.RefreshCount = refreshCount;
			session.Send(G2C_UpgradeStateMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_SelectUpgradeCardResponse> C2G_SelectUpgradeCardRequest(this Session session, C2G_SelectUpgradeCardRequest C2G_SelectUpgradeCardRequest_request)
		{
			return (G2C_SelectUpgradeCardResponse)await session.Call(C2G_SelectUpgradeCardRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_SelectUpgradeCardResponse> C2G_SelectUpgradeCardRequest(this Session session, string cardId)
		{
			using var C2G_SelectUpgradeCardRequest_request = Fantasy.C2G_SelectUpgradeCardRequest.Create();
			C2G_SelectUpgradeCardRequest_request.CardId = cardId;
			return (G2C_SelectUpgradeCardResponse)await session.Call(C2G_SelectUpgradeCardRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_RefreshUpgradeResponse> C2G_RefreshUpgradeRequest(this Session session, C2G_RefreshUpgradeRequest C2G_RefreshUpgradeRequest_request)
		{
			return (G2C_RefreshUpgradeResponse)await session.Call(C2G_RefreshUpgradeRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_RefreshUpgradeResponse> C2G_RefreshUpgradeRequest(this Session session)
		{
			using var C2G_RefreshUpgradeRequest_request = Fantasy.C2G_RefreshUpgradeRequest.Create();
			return (G2C_RefreshUpgradeResponse)await session.Call(C2G_RefreshUpgradeRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_ShopStateMessage(this Session session, G2C_ShopStateMessage G2C_ShopStateMessage_message)
		{
			session.Send(G2C_ShopStateMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_ShopStateMessage(this Session session, long roomId, int waveNumber, bool isOpen, List<ShopCardState> options, int gold, int readyPlayers, int totalPlayers, bool isReady, int refreshCost, int refreshCount)
		{
			using var G2C_ShopStateMessage_message = Fantasy.G2C_ShopStateMessage.Create();
			G2C_ShopStateMessage_message.RoomId = roomId;
			G2C_ShopStateMessage_message.WaveNumber = waveNumber;
			G2C_ShopStateMessage_message.IsOpen = isOpen;
			G2C_ShopStateMessage_message.Options = options;
			G2C_ShopStateMessage_message.Gold = gold;
			G2C_ShopStateMessage_message.ReadyPlayers = readyPlayers;
			G2C_ShopStateMessage_message.TotalPlayers = totalPlayers;
			G2C_ShopStateMessage_message.IsReady = isReady;
			G2C_ShopStateMessage_message.RefreshCost = refreshCost;
			G2C_ShopStateMessage_message.RefreshCount = refreshCount;
			session.Send(G2C_ShopStateMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_PurchaseShopCardResponse> C2G_PurchaseShopCardRequest(this Session session, C2G_PurchaseShopCardRequest C2G_PurchaseShopCardRequest_request)
		{
			return (G2C_PurchaseShopCardResponse)await session.Call(C2G_PurchaseShopCardRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_PurchaseShopCardResponse> C2G_PurchaseShopCardRequest(this Session session, string cardId)
		{
			using var C2G_PurchaseShopCardRequest_request = Fantasy.C2G_PurchaseShopCardRequest.Create();
			C2G_PurchaseShopCardRequest_request.CardId = cardId;
			return (G2C_PurchaseShopCardResponse)await session.Call(C2G_PurchaseShopCardRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_RefreshShopResponse> C2G_RefreshShopRequest(this Session session, C2G_RefreshShopRequest C2G_RefreshShopRequest_request)
		{
			return (G2C_RefreshShopResponse)await session.Call(C2G_RefreshShopRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_RefreshShopResponse> C2G_RefreshShopRequest(this Session session)
		{
			using var C2G_RefreshShopRequest_request = Fantasy.C2G_RefreshShopRequest.Create();
			return (G2C_RefreshShopResponse)await session.Call(C2G_RefreshShopRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_ToggleShopLockResponse> C2G_ToggleShopLockRequest(this Session session, C2G_ToggleShopLockRequest C2G_ToggleShopLockRequest_request)
		{
			return (G2C_ToggleShopLockResponse)await session.Call(C2G_ToggleShopLockRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static async FTask<G2C_ToggleShopLockResponse> C2G_ToggleShopLockRequest(this Session session, int index)
		{
			using var C2G_ToggleShopLockRequest_request = Fantasy.C2G_ToggleShopLockRequest.Create();
			C2G_ToggleShopLockRequest_request.Index = index;
			return (G2C_ToggleShopLockResponse)await session.Call(C2G_ToggleShopLockRequest_request);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_ContinueShopMessage(this Session session, C2G_ContinueShopMessage C2G_ContinueShopMessage_message)
		{
			session.Send(C2G_ContinueShopMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_ContinueShopMessage(this Session session)
		{
			using var message = Fantasy.C2G_ContinueShopMessage.Create();
			session.Send(message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_EnemyHitMessage(this Session session, C2G_EnemyHitMessage C2G_EnemyHitMessage_message)
		{
			session.Send(C2G_EnemyHitMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_EnemyHitMessage(this Session session, long enemyId, string weaponId, long roomId, long hitSequence)
		{
			using var C2G_EnemyHitMessage_message = Fantasy.C2G_EnemyHitMessage.Create();
			C2G_EnemyHitMessage_message.EnemyId = enemyId;
			C2G_EnemyHitMessage_message.WeaponId = weaponId;
			C2G_EnemyHitMessage_message.RoomId = roomId;
			C2G_EnemyHitMessage_message.HitSequence = hitSequence;
			session.Send(C2G_EnemyHitMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_WeaponHitResultMessage(this Session session, G2C_WeaponHitResultMessage G2C_WeaponHitResultMessage_message)
		{
			session.Send(G2C_WeaponHitResultMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_WeaponHitResultMessage(this Session session, long roomId, long roomPlayerId, long serverTick, List<EnemyDamageResult> results)
		{
			using var G2C_WeaponHitResultMessage_message = Fantasy.G2C_WeaponHitResultMessage.Create();
			G2C_WeaponHitResultMessage_message.RoomId = roomId;
			G2C_WeaponHitResultMessage_message.RoomPlayerId = roomPlayerId;
			G2C_WeaponHitResultMessage_message.ServerTick = serverTick;
			G2C_WeaponHitResultMessage_message.Results = results;
			session.Send(G2C_WeaponHitResultMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_WeaponFireMessage(this Session session, C2G_WeaponFireMessage C2G_WeaponFireMessage_message)
		{
			session.Send(C2G_WeaponFireMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_WeaponFireMessage(this Session session, string weaponId, float directionX, float directionZ)
		{
			using var C2G_WeaponFireMessage_message = Fantasy.C2G_WeaponFireMessage.Create();
			C2G_WeaponFireMessage_message.WeaponId = weaponId;
			C2G_WeaponFireMessage_message.DirectionX = directionX;
			C2G_WeaponFireMessage_message.DirectionZ = directionZ;
			session.Send(C2G_WeaponFireMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_WeaponFireMessage(this Session session, G2C_WeaponFireMessage G2C_WeaponFireMessage_message)
		{
			session.Send(G2C_WeaponFireMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_WeaponFireMessage(this Session session, long roomId, long roomPlayerId, string weaponId, float positionX, float positionY, float positionZ, float directionX, float directionZ)
		{
			using var G2C_WeaponFireMessage_message = Fantasy.G2C_WeaponFireMessage.Create();
			G2C_WeaponFireMessage_message.RoomId = roomId;
			G2C_WeaponFireMessage_message.RoomPlayerId = roomPlayerId;
			G2C_WeaponFireMessage_message.WeaponId = weaponId;
			G2C_WeaponFireMessage_message.PositionX = positionX;
			G2C_WeaponFireMessage_message.PositionY = positionY;
			G2C_WeaponFireMessage_message.PositionZ = positionZ;
			G2C_WeaponFireMessage_message.DirectionX = directionX;
			G2C_WeaponFireMessage_message.DirectionZ = directionZ;
			session.Send(G2C_WeaponFireMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_LootSnapshotMessage(this Session session, G2C_LootSnapshotMessage G2C_LootSnapshotMessage_message)
		{
			session.Send(G2C_LootSnapshotMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_LootSnapshotMessage(this Session session, long roomId, long serverTick, List<LootDropState> drops)
		{
			using var G2C_LootSnapshotMessage_message = Fantasy.G2C_LootSnapshotMessage.Create();
			G2C_LootSnapshotMessage_message.RoomId = roomId;
			G2C_LootSnapshotMessage_message.ServerTick = serverTick;
			G2C_LootSnapshotMessage_message.Drops = drops;
			session.Send(G2C_LootSnapshotMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_PickupLootMessage(this Session session, C2G_PickupLootMessage C2G_PickupLootMessage_message)
		{
			session.Send(C2G_PickupLootMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void C2G_PickupLootMessage(this Session session, long dropId)
		{
			using var C2G_PickupLootMessage_message = Fantasy.C2G_PickupLootMessage.Create();
			C2G_PickupLootMessage_message.DropId = dropId;
			session.Send(C2G_PickupLootMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_LootPickedMessage(this Session session, G2C_LootPickedMessage G2C_LootPickedMessage_message)
		{
			session.Send(G2C_LootPickedMessage_message);
		}
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void G2C_LootPickedMessage(this Session session, long roomId, long dropId, long roomPlayerId)
		{
			using var G2C_LootPickedMessage_message = Fantasy.G2C_LootPickedMessage.Create();
			G2C_LootPickedMessage_message.RoomId = roomId;
			G2C_LootPickedMessage_message.DropId = dropId;
			G2C_LootPickedMessage_message.RoomPlayerId = roomPlayerId;
			session.Send(G2C_LootPickedMessage_message);
		}

   }
}