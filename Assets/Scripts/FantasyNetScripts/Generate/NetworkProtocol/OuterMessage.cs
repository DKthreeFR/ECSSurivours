using LightProto;
using System;
using MemoryPack;
using System.Collections.Generic;
using Fantasy;
using Fantasy.Pool;
using Fantasy.Network.Interface;
using Fantasy.Serialize;

#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
#pragma warning disable CS8618
// ReSharper disable InconsistentNaming
// ReSharper disable CollectionNeverUpdated.Global
// ReSharper disable RedundantTypeArgumentsOfMethod
// ReSharper disable PartialTypeWithSinglePart
// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable PreferConcreteValueOverDefault
// ReSharper disable RedundantNameQualifier
// ReSharper disable MemberCanBePrivate.Global
// ReSharper disable CheckNamespace
// ReSharper disable FieldCanBeMadeReadOnly.Global
// ReSharper disable RedundantUsingDirective
// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
namespace Fantasy
{
    [Serializable]
    [ProtoContract]
    public partial class C2G_TestMessage : AMessage, IMessage
    {
        public static C2G_TestMessage Create(bool autoReturn = true)
        {
            var c2G_TestMessage = MessageObjectPool<C2G_TestMessage>.Rent();
            c2G_TestMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_TestMessage.SetIsPool(false);
            }
            
            return c2G_TestMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            Tag = default;
            MessageObjectPool<C2G_TestMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_TestMessage; } 
        [ProtoMember(1)]
        public string Tag { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_TestRequest : AMessage, IRequest
    {
        public static C2G_TestRequest Create(bool autoReturn = true)
        {
            var c2G_TestRequest = MessageObjectPool<C2G_TestRequest>.Rent();
            c2G_TestRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_TestRequest.SetIsPool(false);
            }
            
            return c2G_TestRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            Tag = default;
            MessageObjectPool<C2G_TestRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_TestRequest; } 
        [ProtoIgnore]
        public G2C_TestResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public string Tag { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_TestResponse : AMessage, IResponse
    {
        public static G2C_TestResponse Create(bool autoReturn = true)
        {
            var g2C_TestResponse = MessageObjectPool<G2C_TestResponse>.Rent();
            g2C_TestResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_TestResponse.SetIsPool(false);
            }
            
            return g2C_TestResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            Tag = default;
            MessageObjectPool<G2C_TestResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_TestResponse; } 
        [ProtoMember(2)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public string Tag { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_RegisterRequest : AMessage, IRequest
    {
        public static C2G_RegisterRequest Create(bool autoReturn = true)
        {
            var c2G_RegisterRequest = MessageObjectPool<C2G_RegisterRequest>.Rent();
            c2G_RegisterRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_RegisterRequest.SetIsPool(false);
            }
            
            return c2G_RegisterRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            UserName = default;
            AccountName = default;
            Password = default;
            MessageObjectPool<C2G_RegisterRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_RegisterRequest; } 
        [ProtoIgnore]
        public G2C_RegisterResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public string UserName { get; set; }
        [ProtoMember(2)]
        public string AccountName { get; set; }
        [ProtoMember(3)]
        public string Password { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_RegisterResponse : AMessage, IResponse
    {
        public static G2C_RegisterResponse Create(bool autoReturn = true)
        {
            var g2C_RegisterResponse = MessageObjectPool<G2C_RegisterResponse>.Rent();
            g2C_RegisterResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_RegisterResponse.SetIsPool(false);
            }
            
            return g2C_RegisterResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            AccountId = default;
            UserName = default;
            MessageObjectPool<G2C_RegisterResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_RegisterResponse; } 
        [ProtoMember(3)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
        [ProtoMember(2)]
        public string UserName { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_LoginRequest : AMessage, IRequest
    {
        public static C2G_LoginRequest Create(bool autoReturn = true)
        {
            var c2G_LoginRequest = MessageObjectPool<C2G_LoginRequest>.Rent();
            c2G_LoginRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_LoginRequest.SetIsPool(false);
            }
            
            return c2G_LoginRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            AccountName = default;
            Password = default;
            MessageObjectPool<C2G_LoginRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_LoginRequest; } 
        [ProtoIgnore]
        public G2C_LoginResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public string AccountName { get; set; }
        [ProtoMember(2)]
        public string Password { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_LoginResponse : AMessage, IResponse
    {
        public static G2C_LoginResponse Create(bool autoReturn = true)
        {
            var g2C_LoginResponse = MessageObjectPool<G2C_LoginResponse>.Rent();
            g2C_LoginResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_LoginResponse.SetIsPool(false);
            }
            
            return g2C_LoginResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            AccountId = default;
            UserName = default;
            MessageObjectPool<G2C_LoginResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_LoginResponse; } 
        [ProtoMember(3)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
        [ProtoMember(2)]
        public string UserName { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_AccountReplacedMessage : AMessage, IMessage
    {
        public static G2C_AccountReplacedMessage Create(bool autoReturn = true)
        {
            var g2C_AccountReplacedMessage = MessageObjectPool<G2C_AccountReplacedMessage>.Rent();
            g2C_AccountReplacedMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_AccountReplacedMessage.SetIsPool(false);
            }
            
            return g2C_AccountReplacedMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            Reason = default;
            MessageObjectPool<G2C_AccountReplacedMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_AccountReplacedMessage; } 
        [ProtoMember(1)]
        public string Reason { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_QueryFriendsRequest : AMessage, IRequest
    {
        public static C2G_QueryFriendsRequest Create(bool autoReturn = true)
        {
            var c2G_QueryFriendsRequest = MessageObjectPool<C2G_QueryFriendsRequest>.Rent();
            c2G_QueryFriendsRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_QueryFriendsRequest.SetIsPool(false);
            }
            
            return c2G_QueryFriendsRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MessageObjectPool<C2G_QueryFriendsRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_QueryFriendsRequest; } 
        [ProtoIgnore]
        public G2C_FriendsSnapshotResponse ResponseType { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_FriendsSnapshotResponse : AMessage, IResponse
    {
        public static G2C_FriendsSnapshotResponse Create(bool autoReturn = true)
        {
            var g2C_FriendsSnapshotResponse = MessageObjectPool<G2C_FriendsSnapshotResponse>.Rent();
            g2C_FriendsSnapshotResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_FriendsSnapshotResponse.SetIsPool(false);
            }
            
            return g2C_FriendsSnapshotResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            foreach (var __t in Friends) __t.Dispose();
            Friends.Clear();
            foreach (var __t in Requests) __t.Dispose();
            Requests.Clear();
            MessageObjectPool<G2C_FriendsSnapshotResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_FriendsSnapshotResponse; } 
        [ProtoMember(3)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public List<FriendState> Friends { get; set; } = new List<FriendState>();
        [ProtoMember(2)]
        public List<FriendRequestState> Requests { get; set; } = new List<FriendRequestState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_FriendsSnapshotMessage : AMessage, IMessage
    {
        public static G2C_FriendsSnapshotMessage Create(bool autoReturn = true)
        {
            var g2C_FriendsSnapshotMessage = MessageObjectPool<G2C_FriendsSnapshotMessage>.Rent();
            g2C_FriendsSnapshotMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_FriendsSnapshotMessage.SetIsPool(false);
            }
            
            return g2C_FriendsSnapshotMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            foreach (var __t in Friends) __t.Dispose();
            Friends.Clear();
            foreach (var __t in Requests) __t.Dispose();
            Requests.Clear();
            MessageObjectPool<G2C_FriendsSnapshotMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_FriendsSnapshotMessage; } 
        [ProtoMember(1)]
        public List<FriendState> Friends { get; set; } = new List<FriendState>();
        [ProtoMember(2)]
        public List<FriendRequestState> Requests { get; set; } = new List<FriendRequestState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class FriendState : AMessage, IDisposable
    {
        public static FriendState Create(bool autoReturn = true)
        {
            var friendState = MessageObjectPool<FriendState>.Rent();
            friendState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                friendState.SetIsPool(false);
            }
            
            return friendState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            AccountId = default;
            UserName = default;
            AvatarId = default;
            IsOnline = default;
            MessageObjectPool<FriendState>.Return(this);
        }
        [ProtoMember(1)]
        public long AccountId { get; set; }
        [ProtoMember(2)]
        public string UserName { get; set; }
        [ProtoMember(3)]
        public string AvatarId { get; set; }
        [ProtoMember(4)]
        public bool IsOnline { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class FriendRequestState : AMessage, IDisposable
    {
        public static FriendRequestState Create(bool autoReturn = true)
        {
            var friendRequestState = MessageObjectPool<FriendRequestState>.Rent();
            friendRequestState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                friendRequestState.SetIsPool(false);
            }
            
            return friendRequestState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            AccountId = default;
            UserName = default;
            AvatarId = default;
            MessageObjectPool<FriendRequestState>.Return(this);
        }
        [ProtoMember(1)]
        public long AccountId { get; set; }
        [ProtoMember(2)]
        public string UserName { get; set; }
        [ProtoMember(3)]
        public string AvatarId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_AddFriendRequest : AMessage, IRequest
    {
        public static C2G_AddFriendRequest Create(bool autoReturn = true)
        {
            var c2G_AddFriendRequest = MessageObjectPool<C2G_AddFriendRequest>.Rent();
            c2G_AddFriendRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_AddFriendRequest.SetIsPool(false);
            }
            
            return c2G_AddFriendRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            AccountId = default;
            MessageObjectPool<C2G_AddFriendRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_AddFriendRequest; } 
        [ProtoIgnore]
        public G2C_AddFriendResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_AddFriendResponse : AMessage, IResponse
    {
        public static G2C_AddFriendResponse Create(bool autoReturn = true)
        {
            var g2C_AddFriendResponse = MessageObjectPool<G2C_AddFriendResponse>.Rent();
            g2C_AddFriendResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_AddFriendResponse.SetIsPool(false);
            }
            
            return g2C_AddFriendResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            AccountId = default;
            MessageObjectPool<G2C_AddFriendResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_AddFriendResponse; } 
        [ProtoMember(2)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_RespondFriendRequest : AMessage, IRequest
    {
        public static C2G_RespondFriendRequest Create(bool autoReturn = true)
        {
            var c2G_RespondFriendRequest = MessageObjectPool<C2G_RespondFriendRequest>.Rent();
            c2G_RespondFriendRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_RespondFriendRequest.SetIsPool(false);
            }
            
            return c2G_RespondFriendRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            AccountId = default;
            Accept = default;
            MessageObjectPool<C2G_RespondFriendRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_RespondFriendRequest; } 
        [ProtoIgnore]
        public G2C_RespondFriendResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
        [ProtoMember(2)]
        public bool Accept { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_RespondFriendResponse : AMessage, IResponse
    {
        public static G2C_RespondFriendResponse Create(bool autoReturn = true)
        {
            var g2C_RespondFriendResponse = MessageObjectPool<G2C_RespondFriendResponse>.Rent();
            g2C_RespondFriendResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_RespondFriendResponse.SetIsPool(false);
            }
            
            return g2C_RespondFriendResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            AccountId = default;
            Accept = default;
            MessageObjectPool<G2C_RespondFriendResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_RespondFriendResponse; } 
        [ProtoMember(3)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
        [ProtoMember(2)]
        public bool Accept { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_DeleteFriendRequest : AMessage, IRequest
    {
        public static C2G_DeleteFriendRequest Create(bool autoReturn = true)
        {
            var c2G_DeleteFriendRequest = MessageObjectPool<C2G_DeleteFriendRequest>.Rent();
            c2G_DeleteFriendRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_DeleteFriendRequest.SetIsPool(false);
            }
            
            return c2G_DeleteFriendRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            AccountId = default;
            MessageObjectPool<C2G_DeleteFriendRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_DeleteFriendRequest; } 
        [ProtoIgnore]
        public G2C_DeleteFriendResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_DeleteFriendResponse : AMessage, IResponse
    {
        public static G2C_DeleteFriendResponse Create(bool autoReturn = true)
        {
            var g2C_DeleteFriendResponse = MessageObjectPool<G2C_DeleteFriendResponse>.Rent();
            g2C_DeleteFriendResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_DeleteFriendResponse.SetIsPool(false);
            }
            
            return g2C_DeleteFriendResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            AccountId = default;
            MessageObjectPool<G2C_DeleteFriendResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_DeleteFriendResponse; } 
        [ProtoMember(2)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_SendChatRequest : AMessage, IRequest
    {
        public static C2G_SendChatRequest Create(bool autoReturn = true)
        {
            var c2G_SendChatRequest = MessageObjectPool<C2G_SendChatRequest>.Rent();
            c2G_SendChatRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_SendChatRequest.SetIsPool(false);
            }
            
            return c2G_SendChatRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ToAccountId = default;
            Content = default;
            MessageObjectPool<C2G_SendChatRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_SendChatRequest; } 
        [ProtoIgnore]
        public G2C_SendChatResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public long ToAccountId { get; set; }
        [ProtoMember(2)]
        public string Content { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_SendChatResponse : AMessage, IResponse
    {
        public static G2C_SendChatResponse Create(bool autoReturn = true)
        {
            var g2C_SendChatResponse = MessageObjectPool<G2C_SendChatResponse>.Rent();
            g2C_SendChatResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_SendChatResponse.SetIsPool(false);
            }
            
            return g2C_SendChatResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            ToAccountId = default;
            MessageObjectPool<G2C_SendChatResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_SendChatResponse; } 
        [ProtoMember(2)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long ToAccountId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_ChatMessage : AMessage, IMessage
    {
        public static G2C_ChatMessage Create(bool autoReturn = true)
        {
            var g2C_ChatMessage = MessageObjectPool<G2C_ChatMessage>.Rent();
            g2C_ChatMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_ChatMessage.SetIsPool(false);
            }
            
            return g2C_ChatMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            FromAccountId = default;
            FromUserName = default;
            ToAccountId = default;
            Content = default;
            SentAtUnixMs = default;
            MessageObjectPool<G2C_ChatMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_ChatMessage; } 
        [ProtoMember(1)]
        public long FromAccountId { get; set; }
        [ProtoMember(2)]
        public string FromUserName { get; set; }
        [ProtoMember(3)]
        public long ToAccountId { get; set; }
        [ProtoMember(4)]
        public string Content { get; set; }
        [ProtoMember(5)]
        public long SentAtUnixMs { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_InviteFriendRoomRequest : AMessage, IRequest
    {
        public static C2G_InviteFriendRoomRequest Create(bool autoReturn = true)
        {
            var c2G_InviteFriendRoomRequest = MessageObjectPool<C2G_InviteFriendRoomRequest>.Rent();
            c2G_InviteFriendRoomRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_InviteFriendRoomRequest.SetIsPool(false);
            }
            
            return c2G_InviteFriendRoomRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            AccountId = default;
            MessageObjectPool<C2G_InviteFriendRoomRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_InviteFriendRoomRequest; } 
        [ProtoIgnore]
        public G2C_InviteFriendRoomResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_InviteFriendRoomResponse : AMessage, IResponse
    {
        public static G2C_InviteFriendRoomResponse Create(bool autoReturn = true)
        {
            var g2C_InviteFriendRoomResponse = MessageObjectPool<G2C_InviteFriendRoomResponse>.Rent();
            g2C_InviteFriendRoomResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_InviteFriendRoomResponse.SetIsPool(false);
            }
            
            return g2C_InviteFriendRoomResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            AccountId = default;
            RoomId = default;
            MessageObjectPool<G2C_InviteFriendRoomResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_InviteFriendRoomResponse; } 
        [ProtoMember(3)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long AccountId { get; set; }
        [ProtoMember(2)]
        public long RoomId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_InvitedToRoomMessage : AMessage, IMessage
    {
        public static G2C_InvitedToRoomMessage Create(bool autoReturn = true)
        {
            var g2C_InvitedToRoomMessage = MessageObjectPool<G2C_InvitedToRoomMessage>.Rent();
            g2C_InvitedToRoomMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_InvitedToRoomMessage.SetIsPool(false);
            }
            
            return g2C_InvitedToRoomMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            RoomPlayerId = default;
            RoomName = default;
            MaxPlayerCount = default;
            MessageObjectPool<G2C_InvitedToRoomMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_InvitedToRoomMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long RoomPlayerId { get; set; }
        [ProtoMember(3)]
        public string RoomName { get; set; }
        [ProtoMember(4)]
        public int MaxPlayerCount { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_CreateRoomRequest : AMessage, IRequest
    {
        public static C2G_CreateRoomRequest Create(bool autoReturn = true)
        {
            var c2G_CreateRoomRequest = MessageObjectPool<C2G_CreateRoomRequest>.Rent();
            c2G_CreateRoomRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_CreateRoomRequest.SetIsPool(false);
            }
            
            return c2G_CreateRoomRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomName = default;
            MaxPlayerCount = default;
            MessageObjectPool<C2G_CreateRoomRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_CreateRoomRequest; } 
        [ProtoIgnore]
        public G2C_CreateRoomResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public string RoomName { get; set; }
        [ProtoMember(2)]
        public int MaxPlayerCount { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_CreateRoomResponse : AMessage, IResponse
    {
        public static G2C_CreateRoomResponse Create(bool autoReturn = true)
        {
            var g2C_CreateRoomResponse = MessageObjectPool<G2C_CreateRoomResponse>.Rent();
            g2C_CreateRoomResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_CreateRoomResponse.SetIsPool(false);
            }
            
            return g2C_CreateRoomResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            RoomId = default;
            RoomPlayerId = default;
            RoomName = default;
            MaxPlayerCount = default;
            MessageObjectPool<G2C_CreateRoomResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_CreateRoomResponse; } 
        [ProtoMember(5)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long RoomPlayerId { get; set; }
        [ProtoMember(3)]
        public string RoomName { get; set; }
        [ProtoMember(4)]
        public int MaxPlayerCount { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_JoinRoomRequest : AMessage, IRequest
    {
        public static C2G_JoinRoomRequest Create(bool autoReturn = true)
        {
            var c2G_JoinRoomRequest = MessageObjectPool<C2G_JoinRoomRequest>.Rent();
            c2G_JoinRoomRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_JoinRoomRequest.SetIsPool(false);
            }
            
            return c2G_JoinRoomRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            MessageObjectPool<C2G_JoinRoomRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_JoinRoomRequest; } 
        [ProtoIgnore]
        public G2C_JoinRoomResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public long RoomId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_JoinRoomResponse : AMessage, IResponse
    {
        public static G2C_JoinRoomResponse Create(bool autoReturn = true)
        {
            var g2C_JoinRoomResponse = MessageObjectPool<G2C_JoinRoomResponse>.Rent();
            g2C_JoinRoomResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_JoinRoomResponse.SetIsPool(false);
            }
            
            return g2C_JoinRoomResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            RoomId = default;
            RoomPlayerId = default;
            RoomName = default;
            MaxPlayerCount = default;
            CurrentPlayerCount = default;
            MessageObjectPool<G2C_JoinRoomResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_JoinRoomResponse; } 
        [ProtoMember(6)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long RoomPlayerId { get; set; }
        [ProtoMember(3)]
        public string RoomName { get; set; }
        [ProtoMember(4)]
        public int MaxPlayerCount { get; set; }
        [ProtoMember(5)]
        public int CurrentPlayerCount { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_QueryRoomListRequest : AMessage, IRequest
    {
        public static C2G_QueryRoomListRequest Create(bool autoReturn = true)
        {
            var c2G_QueryRoomListRequest = MessageObjectPool<C2G_QueryRoomListRequest>.Rent();
            c2G_QueryRoomListRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_QueryRoomListRequest.SetIsPool(false);
            }
            
            return c2G_QueryRoomListRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MessageObjectPool<C2G_QueryRoomListRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_QueryRoomListRequest; } 
        [ProtoIgnore]
        public G2C_QueryRoomListResponse ResponseType { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_QueryRoomListResponse : AMessage, IResponse
    {
        public static G2C_QueryRoomListResponse Create(bool autoReturn = true)
        {
            var g2C_QueryRoomListResponse = MessageObjectPool<G2C_QueryRoomListResponse>.Rent();
            g2C_QueryRoomListResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_QueryRoomListResponse.SetIsPool(false);
            }
            
            return g2C_QueryRoomListResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            foreach (var __t in Rooms) __t.Dispose();
            Rooms.Clear();
            MessageObjectPool<G2C_QueryRoomListResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_QueryRoomListResponse; } 
        [ProtoMember(2)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public List<LobbyRoomState> Rooms { get; set; } = new List<LobbyRoomState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class LobbyRoomState : AMessage, IDisposable
    {
        public static LobbyRoomState Create(bool autoReturn = true)
        {
            var lobbyRoomState = MessageObjectPool<LobbyRoomState>.Rent();
            lobbyRoomState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                lobbyRoomState.SetIsPool(false);
            }
            
            return lobbyRoomState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            RoomName = default;
            CurrentPlayerCount = default;
            MaxPlayerCount = default;
            MessageObjectPool<LobbyRoomState>.Return(this);
        }
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public string RoomName { get; set; }
        [ProtoMember(3)]
        public int CurrentPlayerCount { get; set; }
        [ProtoMember(4)]
        public int MaxPlayerCount { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_LeaveRoomRequest : AMessage, IRequest
    {
        public static C2G_LeaveRoomRequest Create(bool autoReturn = true)
        {
            var c2G_LeaveRoomRequest = MessageObjectPool<C2G_LeaveRoomRequest>.Rent();
            c2G_LeaveRoomRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_LeaveRoomRequest.SetIsPool(false);
            }
            
            return c2G_LeaveRoomRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MessageObjectPool<C2G_LeaveRoomRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_LeaveRoomRequest; } 
        [ProtoIgnore]
        public G2C_LeaveRoomResponse ResponseType { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_LeaveRoomResponse : AMessage, IResponse
    {
        public static G2C_LeaveRoomResponse Create(bool autoReturn = true)
        {
            var g2C_LeaveRoomResponse = MessageObjectPool<G2C_LeaveRoomResponse>.Rent();
            g2C_LeaveRoomResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_LeaveRoomResponse.SetIsPool(false);
            }
            
            return g2C_LeaveRoomResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            MessageObjectPool<G2C_LeaveRoomResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_LeaveRoomResponse; } 
        [ProtoMember(1)]
        public uint ErrorCode { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_ReadyMessage : AMessage, IMessage
    {
        public static C2G_ReadyMessage Create(bool autoReturn = true)
        {
            var c2G_ReadyMessage = MessageObjectPool<C2G_ReadyMessage>.Rent();
            c2G_ReadyMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_ReadyMessage.SetIsPool(false);
            }
            
            return c2G_ReadyMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            IsReady = default;
            MessageObjectPool<C2G_ReadyMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_ReadyMessage; } 
        [ProtoMember(1)]
        public bool IsReady { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_StartRoomRequest : AMessage, IRequest
    {
        public static C2G_StartRoomRequest Create(bool autoReturn = true)
        {
            var c2G_StartRoomRequest = MessageObjectPool<C2G_StartRoomRequest>.Rent();
            c2G_StartRoomRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_StartRoomRequest.SetIsPool(false);
            }
            
            return c2G_StartRoomRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MessageObjectPool<C2G_StartRoomRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_StartRoomRequest; } 
        [ProtoIgnore]
        public G2C_StartRoomResponse ResponseType { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_StartRoomResponse : AMessage, IResponse
    {
        public static G2C_StartRoomResponse Create(bool autoReturn = true)
        {
            var g2C_StartRoomResponse = MessageObjectPool<G2C_StartRoomResponse>.Rent();
            g2C_StartRoomResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_StartRoomResponse.SetIsPool(false);
            }
            
            return g2C_StartRoomResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            RoomId = default;
            RoomState = default;
            MessageObjectPool<G2C_StartRoomResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_StartRoomResponse; } 
        [ProtoMember(3)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public int RoomState { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_SelectLoadoutRequest : AMessage, IRequest
    {
        public static C2G_SelectLoadoutRequest Create(bool autoReturn = true)
        {
            var c2G_SelectLoadoutRequest = MessageObjectPool<C2G_SelectLoadoutRequest>.Rent();
            c2G_SelectLoadoutRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_SelectLoadoutRequest.SetIsPool(false);
            }
            
            return c2G_SelectLoadoutRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            CharacterId = default;
            WeaponId = default;
            MessageObjectPool<C2G_SelectLoadoutRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_SelectLoadoutRequest; } 
        [ProtoIgnore]
        public G2C_SelectLoadoutResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public string CharacterId { get; set; }
        [ProtoMember(2)]
        public string WeaponId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_SelectLoadoutResponse : AMessage, IResponse
    {
        public static G2C_SelectLoadoutResponse Create(bool autoReturn = true)
        {
            var g2C_SelectLoadoutResponse = MessageObjectPool<G2C_SelectLoadoutResponse>.Rent();
            g2C_SelectLoadoutResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_SelectLoadoutResponse.SetIsPool(false);
            }
            
            return g2C_SelectLoadoutResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            CharacterId = default;
            WeaponId = default;
            MessageObjectPool<G2C_SelectLoadoutResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_SelectLoadoutResponse; } 
        [ProtoMember(3)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public string CharacterId { get; set; }
        [ProtoMember(2)]
        public string WeaponId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_SetLoadoutReadyMessage : AMessage, IMessage
    {
        public static C2G_SetLoadoutReadyMessage Create(bool autoReturn = true)
        {
            var c2G_SetLoadoutReadyMessage = MessageObjectPool<C2G_SetLoadoutReadyMessage>.Rent();
            c2G_SetLoadoutReadyMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_SetLoadoutReadyMessage.SetIsPool(false);
            }
            
            return c2G_SetLoadoutReadyMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            IsReady = default;
            MessageObjectPool<C2G_SetLoadoutReadyMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_SetLoadoutReadyMessage; } 
        [ProtoMember(1)]
        public bool IsReady { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_RestartRoomMessage : AMessage, IMessage
    {
        public static C2G_RestartRoomMessage Create(bool autoReturn = true)
        {
            var c2G_RestartRoomMessage = MessageObjectPool<C2G_RestartRoomMessage>.Rent();
            c2G_RestartRoomMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_RestartRoomMessage.SetIsPool(false);
            }
            
            return c2G_RestartRoomMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MessageObjectPool<C2G_RestartRoomMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_RestartRoomMessage; } 
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_RoomStateMessage : AMessage, IMessage
    {
        public static G2C_RoomStateMessage Create(bool autoReturn = true)
        {
            var g2C_RoomStateMessage = MessageObjectPool<G2C_RoomStateMessage>.Rent();
            g2C_RoomStateMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_RoomStateMessage.SetIsPool(false);
            }
            
            return g2C_RoomStateMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            RoomName = default;
            MaxPlayerCount = default;
            RoomState = default;
            foreach (var __t in Players) __t.Dispose();
            Players.Clear();
            MessageObjectPool<G2C_RoomStateMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_RoomStateMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public string RoomName { get; set; }
        [ProtoMember(3)]
        public int MaxPlayerCount { get; set; }
        [ProtoMember(4)]
        public int RoomState { get; set; }
        [ProtoMember(5)]
        public List<RoomPlayerState> Players { get; set; } = new List<RoomPlayerState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class RoomPlayerState : AMessage, IDisposable
    {
        public static RoomPlayerState Create(bool autoReturn = true)
        {
            var roomPlayerState = MessageObjectPool<RoomPlayerState>.Rent();
            roomPlayerState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                roomPlayerState.SetIsPool(false);
            }
            
            return roomPlayerState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomPlayerId = default;
            IsReady = default;
            IsOwner = default;
            CharacterId = default;
            WeaponId = default;
            IsLoadoutReady = default;
            IsRestartReady = default;
            foreach (var __t in Weapons) __t.Dispose();
            Weapons.Clear();
            UserName = default;
            MessageObjectPool<RoomPlayerState>.Return(this);
        }
        [ProtoMember(1)]
        public long RoomPlayerId { get; set; }
        [ProtoMember(2)]
        public bool IsReady { get; set; }
        [ProtoMember(3)]
        public bool IsOwner { get; set; }
        [ProtoMember(4)]
        public string CharacterId { get; set; }
        [ProtoMember(5)]
        public string WeaponId { get; set; }
        [ProtoMember(6)]
        public bool IsLoadoutReady { get; set; }
        [ProtoMember(7)]
        public bool IsRestartReady { get; set; }
        [ProtoMember(8)]
        public List<WeaponRuntimeState> Weapons { get; set; } = new List<WeaponRuntimeState>();
        [ProtoMember(9)]
        public string UserName { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class WeaponRuntimeState : AMessage, IDisposable
    {
        public static WeaponRuntimeState Create(bool autoReturn = true)
        {
            var weaponRuntimeState = MessageObjectPool<WeaponRuntimeState>.Rent();
            weaponRuntimeState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                weaponRuntimeState.SetIsPool(false);
            }
            
            return weaponRuntimeState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            WeaponId = default;
            Level = default;
            AttackDamage = default;
            Cooldown = default;
            DetectionSize = default;
            BulletMoveSpeed = default;
            RotationSpeed = default;
            OrbitDistance = default;
            OrbitCount = default;
            AttackRange = default;
            MessageObjectPool<WeaponRuntimeState>.Return(this);
        }
        [ProtoMember(1)]
        public string WeaponId { get; set; }
        [ProtoMember(2)]
        public int Level { get; set; }
        [ProtoMember(3)]
        public int AttackDamage { get; set; }
        [ProtoMember(4)]
        public float Cooldown { get; set; }
        [ProtoMember(5)]
        public float DetectionSize { get; set; }
        [ProtoMember(6)]
        public float BulletMoveSpeed { get; set; }
        [ProtoMember(7)]
        public float RotationSpeed { get; set; }
        [ProtoMember(8)]
        public float OrbitDistance { get; set; }
        [ProtoMember(9)]
        public int OrbitCount { get; set; }
        [ProtoMember(10)]
        public float AttackRange { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_PlayerInputMessage : AMessage, IMessage
    {
        public static C2G_PlayerInputMessage Create(bool autoReturn = true)
        {
            var c2G_PlayerInputMessage = MessageObjectPool<C2G_PlayerInputMessage>.Rent();
            c2G_PlayerInputMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_PlayerInputMessage.SetIsPool(false);
            }
            
            return c2G_PlayerInputMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MoveX = default;
            MoveZ = default;
            InputTick = default;
            MessageObjectPool<C2G_PlayerInputMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_PlayerInputMessage; } 
        [ProtoMember(1)]
        public float MoveX { get; set; }
        [ProtoMember(2)]
        public float MoveZ { get; set; }
        [ProtoMember(3)]
        public long InputTick { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_PlayerSnapshotMessage : AMessage, IMessage
    {
        public static G2C_PlayerSnapshotMessage Create(bool autoReturn = true)
        {
            var g2C_PlayerSnapshotMessage = MessageObjectPool<G2C_PlayerSnapshotMessage>.Rent();
            g2C_PlayerSnapshotMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_PlayerSnapshotMessage.SetIsPool(false);
            }
            
            return g2C_PlayerSnapshotMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            ServerTick = default;
            foreach (var __t in Players) __t.Dispose();
            Players.Clear();
            MessageObjectPool<G2C_PlayerSnapshotMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_PlayerSnapshotMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long ServerTick { get; set; }
        [ProtoMember(3)]
        public List<PlayerPositionState> Players { get; set; } = new List<PlayerPositionState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class PlayerPositionState : AMessage, IDisposable
    {
        public static PlayerPositionState Create(bool autoReturn = true)
        {
            var playerPositionState = MessageObjectPool<PlayerPositionState>.Rent();
            playerPositionState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                playerPositionState.SetIsPool(false);
            }
            
            return playerPositionState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomPlayerId = default;
            PositionX = default;
            PositionY = default;
            PositionZ = default;
            LastProcessedInputTick = default;
            MaxHp = default;
            CurrentHp = default;
            IsDead = default;
            RespawnTicksRemaining = default;
            Gold = default;
            Experience = default;
            PendingUpgradeSelections = default;
            Level = default;
            NextLevelExperience = default;
            PickupRange = default;
            PickupSpeed = default;
            MoveSpeed = default;
            MessageObjectPool<PlayerPositionState>.Return(this);
        }
        [ProtoMember(1)]
        public long RoomPlayerId { get; set; }
        [ProtoMember(2)]
        public float PositionX { get; set; }
        [ProtoMember(3)]
        public float PositionY { get; set; }
        [ProtoMember(4)]
        public float PositionZ { get; set; }
        [ProtoMember(5)]
        public long LastProcessedInputTick { get; set; }
        [ProtoMember(6)]
        public int MaxHp { get; set; }
        [ProtoMember(7)]
        public int CurrentHp { get; set; }
        [ProtoMember(8)]
        public bool IsDead { get; set; }
        [ProtoMember(9)]
        public int RespawnTicksRemaining { get; set; }
        [ProtoMember(10)]
        public int Gold { get; set; }
        [ProtoMember(11)]
        public float Experience { get; set; }
        [ProtoMember(12)]
        public int PendingUpgradeSelections { get; set; }
        [ProtoMember(13)]
        public int Level { get; set; }
        [ProtoMember(14)]
        public float NextLevelExperience { get; set; }
        [ProtoMember(15)]
        public float PickupRange { get; set; }
        [ProtoMember(16)]
        public float PickupSpeed { get; set; }
        [ProtoMember(17)]
        public float MoveSpeed { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_EnemySnapshotMessage : AMessage, IMessage
    {
        public static G2C_EnemySnapshotMessage Create(bool autoReturn = true)
        {
            var g2C_EnemySnapshotMessage = MessageObjectPool<G2C_EnemySnapshotMessage>.Rent();
            g2C_EnemySnapshotMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_EnemySnapshotMessage.SetIsPool(false);
            }
            
            return g2C_EnemySnapshotMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            ServerTick = default;
            foreach (var __t in Enemies) __t.Dispose();
            Enemies.Clear();
            foreach (var __t in Projectiles) __t.Dispose();
            Projectiles.Clear();
            KilledEnemyIds.Clear();
            MessageObjectPool<G2C_EnemySnapshotMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_EnemySnapshotMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long ServerTick { get; set; }
        [ProtoMember(3)]
        public List<EnemyState> Enemies { get; set; } = new List<EnemyState>();
        [ProtoMember(4)]
        public List<EnemyProjectileState> Projectiles { get; set; } = new List<EnemyProjectileState>();
        [ProtoMember(5)]
        public List<long> KilledEnemyIds { get; set; } = new List<long>();
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_WaveStateMessage : AMessage, IMessage
    {
        public static G2C_WaveStateMessage Create(bool autoReturn = true)
        {
            var g2C_WaveStateMessage = MessageObjectPool<G2C_WaveStateMessage>.Rent();
            g2C_WaveStateMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_WaveStateMessage.SetIsPool(false);
            }
            
            return g2C_WaveStateMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            ServerTick = default;
            WaveState = default;
            CurrentWaveNumber = default;
            RemainingEnemies = default;
            RemainingSeconds = default;
            IsWaveEnded = default;
            HasBoss = default;
            MessageObjectPool<G2C_WaveStateMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_WaveStateMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long ServerTick { get; set; }
        [ProtoMember(3)]
        public int WaveState { get; set; }
        [ProtoMember(4)]
        public int CurrentWaveNumber { get; set; }
        [ProtoMember(5)]
        public int RemainingEnemies { get; set; }
        [ProtoMember(6)]
        public int RemainingSeconds { get; set; }
        [ProtoMember(7)]
        public bool IsWaveEnded { get; set; }
        [ProtoMember(8)]
        public bool HasBoss { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_UpgradeStateMessage : AMessage, IMessage
    {
        public static G2C_UpgradeStateMessage Create(bool autoReturn = true)
        {
            var g2C_UpgradeStateMessage = MessageObjectPool<G2C_UpgradeStateMessage>.Rent();
            g2C_UpgradeStateMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_UpgradeStateMessage.SetIsPool(false);
            }
            
            return g2C_UpgradeStateMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            WaveNumber = default;
            IsOpen = default;
            foreach (var __t in Options) __t.Dispose();
            Options.Clear();
            ReadyPlayers = default;
            TotalPlayers = default;
            Gold = default;
            RefreshCost = default;
            RefreshCount = default;
            MessageObjectPool<G2C_UpgradeStateMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_UpgradeStateMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public int WaveNumber { get; set; }
        [ProtoMember(3)]
        public bool IsOpen { get; set; }
        [ProtoMember(4)]
        public List<UpgradeCardState> Options { get; set; } = new List<UpgradeCardState>();
        [ProtoMember(5)]
        public int ReadyPlayers { get; set; }
        [ProtoMember(6)]
        public int TotalPlayers { get; set; }
        [ProtoMember(7)]
        public int Gold { get; set; }
        [ProtoMember(8)]
        public int RefreshCost { get; set; }
        [ProtoMember(9)]
        public int RefreshCount { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class UpgradeCardState : AMessage, IDisposable
    {
        public static UpgradeCardState Create(bool autoReturn = true)
        {
            var upgradeCardState = MessageObjectPool<UpgradeCardState>.Rent();
            upgradeCardState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                upgradeCardState.SetIsPool(false);
            }
            
            return upgradeCardState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            CardId = default;
            EffectType = default;
            AttributeType = default;
            AttributeValue = default;
            DisplayName = default;
            Description = default;
            WeaponId = default;
            MessageObjectPool<UpgradeCardState>.Return(this);
        }
        [ProtoMember(1)]
        public string CardId { get; set; }
        [ProtoMember(2)]
        public int EffectType { get; set; }
        [ProtoMember(3)]
        public int AttributeType { get; set; }
        [ProtoMember(4)]
        public float AttributeValue { get; set; }
        [ProtoMember(5)]
        public string DisplayName { get; set; }
        [ProtoMember(6)]
        public string Description { get; set; }
        [ProtoMember(7)]
        public string WeaponId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_SelectUpgradeCardRequest : AMessage, IRequest
    {
        public static C2G_SelectUpgradeCardRequest Create(bool autoReturn = true)
        {
            var c2G_SelectUpgradeCardRequest = MessageObjectPool<C2G_SelectUpgradeCardRequest>.Rent();
            c2G_SelectUpgradeCardRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_SelectUpgradeCardRequest.SetIsPool(false);
            }
            
            return c2G_SelectUpgradeCardRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            CardId = default;
            MessageObjectPool<C2G_SelectUpgradeCardRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_SelectUpgradeCardRequest; } 
        [ProtoIgnore]
        public G2C_SelectUpgradeCardResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public string CardId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_SelectUpgradeCardResponse : AMessage, IResponse
    {
        public static G2C_SelectUpgradeCardResponse Create(bool autoReturn = true)
        {
            var g2C_SelectUpgradeCardResponse = MessageObjectPool<G2C_SelectUpgradeCardResponse>.Rent();
            g2C_SelectUpgradeCardResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_SelectUpgradeCardResponse.SetIsPool(false);
            }
            
            return g2C_SelectUpgradeCardResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            CardId = default;
            MaxHp = default;
            CurrentHp = default;
            MoveSpeed = default;
            PickupRange = default;
            PickupSpeed = default;
            MessageObjectPool<G2C_SelectUpgradeCardResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_SelectUpgradeCardResponse; } 
        [ProtoMember(7)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public string CardId { get; set; }
        [ProtoMember(2)]
        public int MaxHp { get; set; }
        [ProtoMember(3)]
        public int CurrentHp { get; set; }
        [ProtoMember(4)]
        public float MoveSpeed { get; set; }
        [ProtoMember(5)]
        public float PickupRange { get; set; }
        [ProtoMember(6)]
        public float PickupSpeed { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_RefreshUpgradeRequest : AMessage, IRequest
    {
        public static C2G_RefreshUpgradeRequest Create(bool autoReturn = true)
        {
            var c2G_RefreshUpgradeRequest = MessageObjectPool<C2G_RefreshUpgradeRequest>.Rent();
            c2G_RefreshUpgradeRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_RefreshUpgradeRequest.SetIsPool(false);
            }
            
            return c2G_RefreshUpgradeRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MessageObjectPool<C2G_RefreshUpgradeRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_RefreshUpgradeRequest; } 
        [ProtoIgnore]
        public G2C_RefreshUpgradeResponse ResponseType { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_RefreshUpgradeResponse : AMessage, IResponse
    {
        public static G2C_RefreshUpgradeResponse Create(bool autoReturn = true)
        {
            var g2C_RefreshUpgradeResponse = MessageObjectPool<G2C_RefreshUpgradeResponse>.Rent();
            g2C_RefreshUpgradeResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_RefreshUpgradeResponse.SetIsPool(false);
            }
            
            return g2C_RefreshUpgradeResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            Gold = default;
            RefreshCost = default;
            RefreshCount = default;
            foreach (var __t in Options) __t.Dispose();
            Options.Clear();
            MessageObjectPool<G2C_RefreshUpgradeResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_RefreshUpgradeResponse; } 
        [ProtoMember(5)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public int Gold { get; set; }
        [ProtoMember(2)]
        public int RefreshCost { get; set; }
        [ProtoMember(3)]
        public int RefreshCount { get; set; }
        [ProtoMember(4)]
        public List<UpgradeCardState> Options { get; set; } = new List<UpgradeCardState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_ShopStateMessage : AMessage, IMessage
    {
        public static G2C_ShopStateMessage Create(bool autoReturn = true)
        {
            var g2C_ShopStateMessage = MessageObjectPool<G2C_ShopStateMessage>.Rent();
            g2C_ShopStateMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_ShopStateMessage.SetIsPool(false);
            }
            
            return g2C_ShopStateMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            WaveNumber = default;
            IsOpen = default;
            foreach (var __t in Options) __t.Dispose();
            Options.Clear();
            Gold = default;
            ReadyPlayers = default;
            TotalPlayers = default;
            IsReady = default;
            RefreshCost = default;
            RefreshCount = default;
            MessageObjectPool<G2C_ShopStateMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_ShopStateMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public int WaveNumber { get; set; }
        [ProtoMember(3)]
        public bool IsOpen { get; set; }
        [ProtoMember(4)]
        public List<ShopCardState> Options { get; set; } = new List<ShopCardState>();
        [ProtoMember(5)]
        public int Gold { get; set; }
        [ProtoMember(6)]
        public int ReadyPlayers { get; set; }
        [ProtoMember(7)]
        public int TotalPlayers { get; set; }
        [ProtoMember(8)]
        public bool IsReady { get; set; }
        [ProtoMember(9)]
        public int RefreshCost { get; set; }
        [ProtoMember(10)]
        public int RefreshCount { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class ShopCardState : AMessage, IDisposable
    {
        public static ShopCardState Create(bool autoReturn = true)
        {
            var shopCardState = MessageObjectPool<ShopCardState>.Rent();
            shopCardState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                shopCardState.SetIsPool(false);
            }
            
            return shopCardState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            CardId = default;
            EffectType = default;
            AttributeType = default;
            AttributeValue = default;
            Price = default;
            WeaponId = default;
            IsLocked = default;
            MessageObjectPool<ShopCardState>.Return(this);
        }
        [ProtoMember(1)]
        public string CardId { get; set; }
        [ProtoMember(2)]
        public int EffectType { get; set; }
        [ProtoMember(3)]
        public int AttributeType { get; set; }
        [ProtoMember(4)]
        public float AttributeValue { get; set; }
        [ProtoMember(5)]
        public int Price { get; set; }
        [ProtoMember(6)]
        public string WeaponId { get; set; }
        [ProtoMember(7)]
        public bool IsLocked { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_PurchaseShopCardRequest : AMessage, IRequest
    {
        public static C2G_PurchaseShopCardRequest Create(bool autoReturn = true)
        {
            var c2G_PurchaseShopCardRequest = MessageObjectPool<C2G_PurchaseShopCardRequest>.Rent();
            c2G_PurchaseShopCardRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_PurchaseShopCardRequest.SetIsPool(false);
            }
            
            return c2G_PurchaseShopCardRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            CardId = default;
            MessageObjectPool<C2G_PurchaseShopCardRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_PurchaseShopCardRequest; } 
        [ProtoIgnore]
        public G2C_PurchaseShopCardResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public string CardId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_PurchaseShopCardResponse : AMessage, IResponse
    {
        public static G2C_PurchaseShopCardResponse Create(bool autoReturn = true)
        {
            var g2C_PurchaseShopCardResponse = MessageObjectPool<G2C_PurchaseShopCardResponse>.Rent();
            g2C_PurchaseShopCardResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_PurchaseShopCardResponse.SetIsPool(false);
            }
            
            return g2C_PurchaseShopCardResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            CardId = default;
            Gold = default;
            MaxHp = default;
            CurrentHp = default;
            MoveSpeed = default;
            PickupRange = default;
            PickupSpeed = default;
            foreach (var __t in Weapons) __t.Dispose();
            Weapons.Clear();
            MessageObjectPool<G2C_PurchaseShopCardResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_PurchaseShopCardResponse; } 
        [ProtoMember(9)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public string CardId { get; set; }
        [ProtoMember(2)]
        public int Gold { get; set; }
        [ProtoMember(3)]
        public int MaxHp { get; set; }
        [ProtoMember(4)]
        public int CurrentHp { get; set; }
        [ProtoMember(5)]
        public float MoveSpeed { get; set; }
        [ProtoMember(6)]
        public float PickupRange { get; set; }
        [ProtoMember(7)]
        public float PickupSpeed { get; set; }
        [ProtoMember(8)]
        public List<WeaponRuntimeState> Weapons { get; set; } = new List<WeaponRuntimeState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_RefreshShopRequest : AMessage, IRequest
    {
        public static C2G_RefreshShopRequest Create(bool autoReturn = true)
        {
            var c2G_RefreshShopRequest = MessageObjectPool<C2G_RefreshShopRequest>.Rent();
            c2G_RefreshShopRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_RefreshShopRequest.SetIsPool(false);
            }
            
            return c2G_RefreshShopRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MessageObjectPool<C2G_RefreshShopRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_RefreshShopRequest; } 
        [ProtoIgnore]
        public G2C_RefreshShopResponse ResponseType { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_RefreshShopResponse : AMessage, IResponse
    {
        public static G2C_RefreshShopResponse Create(bool autoReturn = true)
        {
            var g2C_RefreshShopResponse = MessageObjectPool<G2C_RefreshShopResponse>.Rent();
            g2C_RefreshShopResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_RefreshShopResponse.SetIsPool(false);
            }
            
            return g2C_RefreshShopResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            Gold = default;
            RefreshCost = default;
            RefreshCount = default;
            foreach (var __t in Options) __t.Dispose();
            Options.Clear();
            MessageObjectPool<G2C_RefreshShopResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_RefreshShopResponse; } 
        [ProtoMember(5)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public int Gold { get; set; }
        [ProtoMember(2)]
        public int RefreshCost { get; set; }
        [ProtoMember(3)]
        public int RefreshCount { get; set; }
        [ProtoMember(4)]
        public List<ShopCardState> Options { get; set; } = new List<ShopCardState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_ToggleShopLockRequest : AMessage, IRequest
    {
        public static C2G_ToggleShopLockRequest Create(bool autoReturn = true)
        {
            var c2G_ToggleShopLockRequest = MessageObjectPool<C2G_ToggleShopLockRequest>.Rent();
            c2G_ToggleShopLockRequest.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_ToggleShopLockRequest.SetIsPool(false);
            }
            
            return c2G_ToggleShopLockRequest;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            Index = default;
            MessageObjectPool<C2G_ToggleShopLockRequest>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_ToggleShopLockRequest; } 
        [ProtoIgnore]
        public G2C_ToggleShopLockResponse ResponseType { get; set; }
        [ProtoMember(1)]
        public int Index { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_ToggleShopLockResponse : AMessage, IResponse
    {
        public static G2C_ToggleShopLockResponse Create(bool autoReturn = true)
        {
            var g2C_ToggleShopLockResponse = MessageObjectPool<G2C_ToggleShopLockResponse>.Rent();
            g2C_ToggleShopLockResponse.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_ToggleShopLockResponse.SetIsPool(false);
            }
            
            return g2C_ToggleShopLockResponse;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ErrorCode = 0;
            Index = default;
            IsLocked = default;
            MessageObjectPool<G2C_ToggleShopLockResponse>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_ToggleShopLockResponse; } 
        [ProtoMember(3)]
        public uint ErrorCode { get; set; }
        [ProtoMember(1)]
        public int Index { get; set; }
        [ProtoMember(2)]
        public bool IsLocked { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_ContinueShopMessage : AMessage, IMessage
    {
        public static C2G_ContinueShopMessage Create(bool autoReturn = true)
        {
            var c2G_ContinueShopMessage = MessageObjectPool<C2G_ContinueShopMessage>.Rent();
            c2G_ContinueShopMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_ContinueShopMessage.SetIsPool(false);
            }
            
            return c2G_ContinueShopMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            MessageObjectPool<C2G_ContinueShopMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_ContinueShopMessage; } 
    }
    [Serializable]
    [ProtoContract]
    public partial class EnemyState : AMessage, IDisposable
    {
        public static EnemyState Create(bool autoReturn = true)
        {
            var enemyState = MessageObjectPool<EnemyState>.Rent();
            enemyState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                enemyState.SetIsPool(false);
            }
            
            return enemyState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            EnemyId = default;
            EnemyType = default;
            PositionX = default;
            PositionY = default;
            PositionZ = default;
            RotationY = default;
            MaxHp = default;
            CurrentHp = default;
            foreach (var __t in Path) __t.Dispose();
            Path.Clear();
            MessageObjectPool<EnemyState>.Return(this);
        }
        [ProtoMember(1)]
        public long EnemyId { get; set; }
        [ProtoMember(2)]
        public int EnemyType { get; set; }
        [ProtoMember(3)]
        public float PositionX { get; set; }
        [ProtoMember(4)]
        public float PositionY { get; set; }
        [ProtoMember(5)]
        public float PositionZ { get; set; }
        [ProtoMember(6)]
        public float RotationY { get; set; }
        [ProtoMember(7)]
        public int MaxHp { get; set; }
        [ProtoMember(8)]
        public int CurrentHp { get; set; }
        [ProtoMember(9)]
        public List<EnemyPathNode> Path { get; set; } = new List<EnemyPathNode>();
    }
    [Serializable]
    [ProtoContract]
    public partial class EnemyPathNode : AMessage, IDisposable
    {
        public static EnemyPathNode Create(bool autoReturn = true)
        {
            var enemyPathNode = MessageObjectPool<EnemyPathNode>.Rent();
            enemyPathNode.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                enemyPathNode.SetIsPool(false);
            }
            
            return enemyPathNode;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            PositionX = default;
            PositionY = default;
            PositionZ = default;
            MessageObjectPool<EnemyPathNode>.Return(this);
        }
        [ProtoMember(1)]
        public float PositionX { get; set; }
        [ProtoMember(2)]
        public float PositionY { get; set; }
        [ProtoMember(3)]
        public float PositionZ { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class EnemyProjectileState : AMessage, IDisposable
    {
        public static EnemyProjectileState Create(bool autoReturn = true)
        {
            var enemyProjectileState = MessageObjectPool<EnemyProjectileState>.Rent();
            enemyProjectileState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                enemyProjectileState.SetIsPool(false);
            }
            
            return enemyProjectileState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            ProjectileId = default;
            SourceEnemyId = default;
            PositionX = default;
            PositionY = default;
            PositionZ = default;
            VelocityX = default;
            VelocityZ = default;
            MessageObjectPool<EnemyProjectileState>.Return(this);
        }
        [ProtoMember(1)]
        public long ProjectileId { get; set; }
        [ProtoMember(2)]
        public long SourceEnemyId { get; set; }
        [ProtoMember(3)]
        public float PositionX { get; set; }
        [ProtoMember(4)]
        public float PositionY { get; set; }
        [ProtoMember(5)]
        public float PositionZ { get; set; }
        [ProtoMember(6)]
        public float VelocityX { get; set; }
        [ProtoMember(7)]
        public float VelocityZ { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_EnemyHitMessage : AMessage, IMessage
    {
        public static C2G_EnemyHitMessage Create(bool autoReturn = true)
        {
            var c2G_EnemyHitMessage = MessageObjectPool<C2G_EnemyHitMessage>.Rent();
            c2G_EnemyHitMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_EnemyHitMessage.SetIsPool(false);
            }
            
            return c2G_EnemyHitMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            EnemyId = default;
            WeaponId = default;
            RoomId = default;
            HitSequence = default;
            MessageObjectPool<C2G_EnemyHitMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_EnemyHitMessage; } 
        [ProtoMember(1)]
        public long EnemyId { get; set; }
        [ProtoMember(2)]
        public string WeaponId { get; set; }
        [ProtoMember(3)]
        public long RoomId { get; set; }
        [ProtoMember(4)]
        public long HitSequence { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_WeaponHitResultMessage : AMessage, IMessage
    {
        public static G2C_WeaponHitResultMessage Create(bool autoReturn = true)
        {
            var g2C_WeaponHitResultMessage = MessageObjectPool<G2C_WeaponHitResultMessage>.Rent();
            g2C_WeaponHitResultMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_WeaponHitResultMessage.SetIsPool(false);
            }
            
            return g2C_WeaponHitResultMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            RoomPlayerId = default;
            ServerTick = default;
            foreach (var __t in Results) __t.Dispose();
            Results.Clear();
            MessageObjectPool<G2C_WeaponHitResultMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_WeaponHitResultMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long RoomPlayerId { get; set; }
        [ProtoMember(3)]
        public long ServerTick { get; set; }
        [ProtoMember(4)]
        public List<EnemyDamageResult> Results { get; set; } = new List<EnemyDamageResult>();
    }
    [Serializable]
    [ProtoContract]
    public partial class EnemyDamageResult : AMessage, IDisposable
    {
        public static EnemyDamageResult Create(bool autoReturn = true)
        {
            var enemyDamageResult = MessageObjectPool<EnemyDamageResult>.Rent();
            enemyDamageResult.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                enemyDamageResult.SetIsPool(false);
            }
            
            return enemyDamageResult;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            HitSequence = default;
            EnemyId = default;
            Damage = default;
            PositionX = default;
            PositionY = default;
            PositionZ = default;
            MessageObjectPool<EnemyDamageResult>.Return(this);
        }
        [ProtoMember(1)]
        public long HitSequence { get; set; }
        [ProtoMember(2)]
        public long EnemyId { get; set; }
        [ProtoMember(3)]
        public int Damage { get; set; }
        [ProtoMember(4)]
        public float PositionX { get; set; }
        [ProtoMember(5)]
        public float PositionY { get; set; }
        [ProtoMember(6)]
        public float PositionZ { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_WeaponFireMessage : AMessage, IMessage
    {
        public static C2G_WeaponFireMessage Create(bool autoReturn = true)
        {
            var c2G_WeaponFireMessage = MessageObjectPool<C2G_WeaponFireMessage>.Rent();
            c2G_WeaponFireMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_WeaponFireMessage.SetIsPool(false);
            }
            
            return c2G_WeaponFireMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            WeaponId = default;
            DirectionX = default;
            DirectionZ = default;
            MessageObjectPool<C2G_WeaponFireMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_WeaponFireMessage; } 
        [ProtoMember(1)]
        public string WeaponId { get; set; }
        [ProtoMember(2)]
        public float DirectionX { get; set; }
        [ProtoMember(3)]
        public float DirectionZ { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_WeaponFireMessage : AMessage, IMessage
    {
        public static G2C_WeaponFireMessage Create(bool autoReturn = true)
        {
            var g2C_WeaponFireMessage = MessageObjectPool<G2C_WeaponFireMessage>.Rent();
            g2C_WeaponFireMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_WeaponFireMessage.SetIsPool(false);
            }
            
            return g2C_WeaponFireMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            RoomPlayerId = default;
            WeaponId = default;
            PositionX = default;
            PositionY = default;
            PositionZ = default;
            DirectionX = default;
            DirectionZ = default;
            MessageObjectPool<G2C_WeaponFireMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_WeaponFireMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long RoomPlayerId { get; set; }
        [ProtoMember(3)]
        public string WeaponId { get; set; }
        [ProtoMember(4)]
        public float PositionX { get; set; }
        [ProtoMember(5)]
        public float PositionY { get; set; }
        [ProtoMember(6)]
        public float PositionZ { get; set; }
        [ProtoMember(7)]
        public float DirectionX { get; set; }
        [ProtoMember(8)]
        public float DirectionZ { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_LootSnapshotMessage : AMessage, IMessage
    {
        public static G2C_LootSnapshotMessage Create(bool autoReturn = true)
        {
            var g2C_LootSnapshotMessage = MessageObjectPool<G2C_LootSnapshotMessage>.Rent();
            g2C_LootSnapshotMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_LootSnapshotMessage.SetIsPool(false);
            }
            
            return g2C_LootSnapshotMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            ServerTick = default;
            foreach (var __t in Drops) __t.Dispose();
            Drops.Clear();
            MessageObjectPool<G2C_LootSnapshotMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_LootSnapshotMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long ServerTick { get; set; }
        [ProtoMember(3)]
        public List<LootDropState> Drops { get; set; } = new List<LootDropState>();
    }
    [Serializable]
    [ProtoContract]
    public partial class C2G_PickupLootMessage : AMessage, IMessage
    {
        public static C2G_PickupLootMessage Create(bool autoReturn = true)
        {
            var c2G_PickupLootMessage = MessageObjectPool<C2G_PickupLootMessage>.Rent();
            c2G_PickupLootMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                c2G_PickupLootMessage.SetIsPool(false);
            }
            
            return c2G_PickupLootMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            DropId = default;
            MessageObjectPool<C2G_PickupLootMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.C2G_PickupLootMessage; } 
        [ProtoMember(1)]
        public long DropId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class G2C_LootPickedMessage : AMessage, IMessage
    {
        public static G2C_LootPickedMessage Create(bool autoReturn = true)
        {
            var g2C_LootPickedMessage = MessageObjectPool<G2C_LootPickedMessage>.Rent();
            g2C_LootPickedMessage.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                g2C_LootPickedMessage.SetIsPool(false);
            }
            
            return g2C_LootPickedMessage;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            RoomId = default;
            DropId = default;
            RoomPlayerId = default;
            MessageObjectPool<G2C_LootPickedMessage>.Return(this);
        }
        public uint OpCode() { return OuterOpcode.G2C_LootPickedMessage; } 
        [ProtoMember(1)]
        public long RoomId { get; set; }
        [ProtoMember(2)]
        public long DropId { get; set; }
        [ProtoMember(3)]
        public long RoomPlayerId { get; set; }
    }
    [Serializable]
    [ProtoContract]
    public partial class LootDropState : AMessage, IDisposable
    {
        public static LootDropState Create(bool autoReturn = true)
        {
            var lootDropState = MessageObjectPool<LootDropState>.Rent();
            lootDropState.AutoReturn = autoReturn;
            
            if (!autoReturn)
            {
                lootDropState.SetIsPool(false);
            }
            
            return lootDropState;
        }
        
        public void Return()
        {
            if (!AutoReturn)
            {
                SetIsPool(true);
                AutoReturn = true;
            }
            else if (!IsPool())
            {
                return;
            }
            Dispose();
        }

        public void Dispose()
        {
            if (!IsPool()) return; 
            DropId = default;
            DropType = default;
            PositionX = default;
            PositionY = default;
            PositionZ = default;
            Value = default;
            AttractedRoomPlayerId = default;
            MessageObjectPool<LootDropState>.Return(this);
        }
        [ProtoMember(1)]
        public long DropId { get; set; }
        [ProtoMember(2)]
        public int DropType { get; set; }
        [ProtoMember(3)]
        public float PositionX { get; set; }
        [ProtoMember(4)]
        public float PositionY { get; set; }
        [ProtoMember(5)]
        public float PositionZ { get; set; }
        [ProtoMember(6)]
        public float Value { get; set; }
        [ProtoMember(7)]
        public long AttractedRoomPlayerId { get; set; }
    }
}