using System.Diagnostics;
using System.Reflection;
using Fantasy;
using Fantasy.Async;
using Fantasy.Entitas;
using Fantasy.Helper;
using Fantasy.IdFactory;

Log.Initialize("CombatRegression");
typeof(Scene).Assembly.EnsureLoaded();
typeof(Room).Assembly.EnsureLoaded();
typeof(RoomDamageSimulation).Assembly.EnsureLoaded();
IdFactoryHelper.Initialize(IdFactoryType.Default);
var scene = new CombatTestScene();
Check(WaveConfigStore.EnsureLoaded(out var configError), configError);

var tests = new (string Name, Action Run)[]
{
    ("expanded shop draws four distinct cards from all eight and preserves locks", () =>
    {
        var all = new HashSet<string>();
        for (var sequence = 0; sequence < 64; sequence++)
        {
            var order = ShopCardCatalog.GetOptions(123, 2, 456, sequence);
            Equal(8, order.Count, "full catalog size");
            Equal(8, order.Select(card => card.CardId).Distinct().Count(), "catalog duplicates");
            var repeat = ShopCardCatalog.GetOptions(123, 2, 456, sequence);
            Check(order.Select(card => card.CardId).SequenceEqual(repeat.Select(card => card.CardId)), "draw must be reproducible");
            foreach (var card in order.Take(4)) all.Add(card.CardId);
        }
        Equal(8, all.Count, "all eight cards must be drawable in four slots");
        var (manager, room, player, session) = SetupSession();
        player.IsUpgradeReady = true;
        player.Gold = 100;
        Check(ShopSettlementHelper.OpenForPlayer(room, player), "shop open failed");
        Equal(4, player.ShopOptionCardIds.Count, "initial display slots");
        var locked = player.ShopOptionCardIds[0];
        player.LockedShopCardIds.Add(locked);
        Check(ShopSettlementHelper.TryRefresh(manager, session, out _, out _, out _, out _), "refresh failed");
        Equal(4, player.ShopOptionCardIds.Count, "refreshed display slots");
        Equal(4, player.ShopOptionCardIds.Distinct().Count(), "refreshed duplicate");
        Check(player.ShopOptionCardIds.Contains(locked), "lock was lost");
    }),
    ("three new item purchases charge gold and apply every effect including repeat copies", () =>
    {
        var (manager, room, player, session) = SetupSession();
        player.IsUpgradeReady = true;
        player.Gold = 200;
        player.PickupSpeed = 5f;
        var initialSpeed = player.MoveSpeed;
        Check(ShopSettlementHelper.OpenForPlayer(room, player), "shop open failed");
        foreach (var id in new[] { "ProtectiveVestItem", "PowerBootsItem", "MagneticCollectorItem", "ProtectiveVestItem" })
        {
            player.ShopOptionCardIds.Clear();
            player.ShopOptionCardIds.Add(id);
            Check(ShopSettlementHelper.TryPurchase(manager, session, id, out _, out _, out _, out _), "item purchase failed: " + id);
            Equal(4, player.ShopOptionCardIds.Count, "purchase must refill");
        }
        Equal(160, player.MaxHp, "vest max HP must stack");
        Equal(160, player.CurrentHp, "vest current HP follows existing health rule");
        Equal(initialSpeed, player.MoveSpeed, "two vests and boots speed");
        Equal(3.5f, player.PickupRange, "magnet range");
        Equal(8f, player.PickupSpeed, "boots and magnet speed");
        Equal(110, player.Gold, "all prices must be charged");
        Check(!ShopSettlementHelper.TryPurchase(manager, session, "not-a-card", out _, out _, out _, out _), "invalid card accepted");
        Equal(110, player.Gold, "invalid purchase must not charge");
    }),
    ("shotgun unlock upgrade and cooldown floor coexist with straight weapon", () =>
    {
        Check(LoadoutCatalog.IsValid(LoadoutCatalog.PlayerCharacterId, LoadoutCatalog.ShotgunWeaponId), "loadout rejects shotgun");
        var (manager, room, player, session) = SetupSession();
        player.IsUpgradeReady = true;
        player.Gold = 500;
        Check(ShopSettlementHelper.OpenForPlayer(room, player), "shop open failed");
        for (var purchase = 0; purchase < 11; purchase++)
        {
            player.ShopOptionCardIds.Clear();
            player.ShopOptionCardIds.Add(LoadoutCatalog.ShotgunWeaponId);
            Check(ShopSettlementHelper.TryPurchase(manager, session, LoadoutCatalog.ShotgunWeaponId,
                out _, out _, out _, out _), "shotgun purchase failed");
        }
        Equal(2, player.Weapons.Count, "upgrade must not consume another weapon slot");
        var shotgun = player.Weapons.Single(item => item.WeaponId == LoadoutCatalog.ShotgunWeaponId);
        Equal(11, shotgun.Level, "level count");
        Equal(150, shotgun.AttackDamage, "upgrade damage");
        Equal(11f, shotgun.DetectionSize, "upgrade range");
        Check(MathF.Abs(shotgun.Cooldown - 0.15f) < 0.0001f, "cooldown floor");
        Equal(10, player.Weapons.Single(item => item.WeaponId == LoadoutCatalog.StraightWeaponId).AttackDamage,
            "shotgun upgrades must not change straight weapon");
    }),
    ("five shotgun pellets plus straight hit accumulate once in the same damage tick", () =>
    {
        var (room, player, enemy) = Setup();
        Check(ShopCardCatalog.TryCreateWeapon(LoadoutCatalog.ShotgunWeaponId, out var shotgun), "shotgun missing");
        player.Weapons.Add(shotgun);
        enemy.MaxHp = enemy.CurrentHp = 1000;
        for (var pellet = 1; pellet <= 5; pellet++)
            Check(Hit(room, player, enemy, pellet, LoadoutCatalog.ShotgunWeaponId), "shotgun pellet rejected");
        Check(Hit(room, player, enemy, 6), "straight simultaneous hit rejected");
        Equal(1000, enemy.CurrentHp, "collection must not change HP");
        RoomDamageSimulation.Resolve(room);
        Equal(740, enemy.CurrentHp, "all five pellets and straight must count");
        Check(!Hit(room, player, enemy, 5, LoadoutCatalog.ShotgunWeaponId), "duplicate pellet accepted");
        enemy.PositionX = 7f;
        Check(!Hit(room, player, enemy, 7, LoadoutCatalog.ShotgunWeaponId), "out of shotgun range accepted");
    }),
    ("straight and shotgun visual fire have independent per weapon tick limits", () =>
    {
        var (_, _, player, session) = SetupSession();
        Check(ShopCardCatalog.TryCreateWeapon(LoadoutCatalog.ShotgunWeaponId, out var shotgun), "shotgun missing");
        player.Weapons.Add(shotgun);
        var handler = new C2G_WeaponFireMessageHandler();
        foreach (var id in new[] { LoadoutCatalog.StraightWeaponId, LoadoutCatalog.ShotgunWeaponId })
            RunMessage(handler, session, new C2G_WeaponFireMessage { WeaponId = id, DirectionX = 1f });
        Equal(0L, player.Weapons[0].LastFireServerTick, "straight fire accepted");
        Equal(0L, shotgun.LastFireServerTick, "shotgun same tick accepted");
    }),

    ("multiple weapons and two bullets of one weapon accumulate before settlement", () =>
    {
        var (room, player, enemy) = Setup();
        player.Weapons.Add(Weapon(LoadoutCatalog.CircleWeaponId, 20));
        player.Weapons.Add(Weapon(LoadoutCatalog.AreaWeaponId, 30));
        Check(Hit(room, player, enemy, 1), "straight hit rejected");
        Check(Hit(room, player, enemy, 2, LoadoutCatalog.CircleWeaponId), "circle hit rejected");
        Check(Hit(room, player, enemy, 3, LoadoutCatalog.AreaWeaponId), "area hit rejected");
        Check(Hit(room, player, enemy, 4), "second straight bullet rejected");
        Equal(100, enemy.CurrentHp, "collection must not change HP");
        RoomDamageSimulation.Resolve(room);
        Equal(30, enemy.CurrentHp, "all four hits must count");
        Equal(0, room.PendingEnemyDamage.Count, "buffer must drain");
        RoomDamageSimulation.Resolve(room);
        Equal(30, enemy.CurrentHp, "next tick must not repeat damage");
    }),
    ("different players can hit the same enemy in the same tick", () =>
    {
        var (room, first, enemy) = Setup();
        var second = AddPlayer(room, 20);
        Check(Hit(room, first, enemy, 1) && Hit(room, second, enemy, 1), "player sequences must be independent");
        RoomDamageSimulation.Resolve(room);
        Equal(70, enemy.CurrentHp, "both players must count");
    }),
    ("A B A targets retain all three independent hits", () =>
    {
        var (room, player, first) = Setup();
        var second = AddEnemy(room);
        Check(Hit(room, player, first, 1), "first hit rejected");
        Check(Hit(room, player, second, 2), "second hit rejected");
        Check(Hit(room, player, first, 3), "third hit rejected");
        RoomDamageSimulation.Resolve(room);
        Equal(80, first.CurrentHp, "A must receive two hits");
        Equal(90, second.CurrentHp, "B must receive one hit");
    }),
    ("repeated and older network submissions are ignored", () =>
    {
        var (room, player, enemy) = Setup();
        Check(Hit(room, player, enemy, 1), "first hit rejected");
        Check(!Hit(room, player, enemy, 1), "duplicate accepted");
        Check(Hit(room, player, enemy, 2), "new hit rejected");
        Check(!Hit(room, player, enemy, 1), "old hit accepted");
        RoomDamageSimulation.Resolve(room);
        Equal(80, enemy.CurrentHp, "only unique submissions count");
    }),
    ("wrong room dead attacker unknown weapon and range are rejected", () =>
    {
        var (room, player, enemy) = Setup();
        var message = Message(room, enemy, 1);
        message.RoomId++;
        Check(!PlayerWeaponHitValidator.TryQueue(room, player, message), "wrong room accepted");
        player.IsDead = true;
        Check(!Hit(room, player, enemy, 1), "dead attacker accepted");
        player.IsDead = false;
        Check(!Hit(room, player, enemy, 1, "unknown"), "unknown weapon accepted");
        enemy.PositionX = 1000f;
        Check(!Hit(room, player, enemy, 1), "out of range accepted");
        enemy.PositionX = float.NaN;
        Check(!Hit(room, player, enemy, 1), "invalid position accepted");
        Equal(0, room.PendingEnemyDamage.Count, "rejected hits must not queue");
    }),
    ("two melee enemies and two projectiles all damage the same player", () =>
    {
        var (room, player, _) = Setup();
        AddEnemy(room);
        AddProjectile(room, player, 7f);
        AddProjectile(room, player, 9f);
        EnemyAttackSimulation.Run(room, 0f);
        Equal(100, player.CurrentHp, "enemy attacks must only queue damage");
        Equal(0, room.EnemyProjectiles.Count, "hit projectiles must be removed");
        RoomDamageSimulation.Resolve(room);
        Equal(80, player.CurrentHp, "2 + 2 + 7 + 9 damage must all count");
    }),
    ("lethal batch marks player dead once and clears movement", () =>
    {
        var (room, player, _) = Setup();
        player.CurrentHp = 3;
        player.InputMoveX = 1f;
        player.InputMoveZ = 1f;
        AddEnemy(room);
        AddProjectile(room, player, 9f);
        EnemyAttackSimulation.Run(room, 0f);
        Check(!player.IsDead, "death must wait for settlement");
        RoomDamageSimulation.Resolve(room);
        Check(player.IsDead, "lethal batch did not kill player");
        Equal(0, player.CurrentHp, "HP must clamp to zero");
        Equal(90, player.RespawnTicksRemaining, "respawn countdown");
        Equal(0f, player.InputMoveX, "X input must clear");
        Equal(0f, player.InputMoveZ, "Z input must clear");
        player.RespawnTicksRemaining = 40;
        RoomDamageSimulation.QueuePlayerDamage(room, player.Id, 10f);
        RoomDamageSimulation.Resolve(room);
        Equal(40, player.RespawnTicksRemaining, "dead player must not restart respawn timer");
    }),
    ("multiple lethal enemy hits produce one kill and one set of loot", () =>
    {
        var (room, player, enemy) = Setup();
        var enemyId = enemy.Id;
        enemy.CurrentHp = 15;
        Check(Hit(room, player, enemy, 1) && Hit(room, player, enemy, 2), "both lethal batch hits must queue");
        RoomDamageSimulation.Resolve(room);
        Equal(0, room.Enemies.Count, "dead enemy must be removed");
        Equal(1, room.PendingKilledEnemyIds.Count, "one kill event");
        Equal(enemyId, room.PendingKilledEnemyIds[0], "kill target");
        Equal(2, room.LootDrops.Count, "one experience and one gold drop");
        RoomDamageSimulation.Resolve(room);
        Equal(2, room.LootDrops.Count, "repeated settlement must not duplicate loot");
        Equal(1, room.PendingKilledEnemyIds.Count, "repeated settlement must not duplicate kill");
    }),
    ("ended waves reject hits and discard pending damage", () =>
    {
        var (room, player, enemy) = Setup();
        Check(Hit(room, player, enemy, 1), "initial hit rejected");
        RoomDamageSimulation.QueuePlayerDamage(room, player.Id, 10f);
        room.IsWaveEnded = true;
        Check(!Hit(room, player, enemy, 2), "settlement phase accepted a hit");
        RoomDamageSimulation.Resolve(room);
        Equal(100, enemy.CurrentHp, "old enemy damage must not apply");
        Equal(100, player.CurrentHp, "old player damage must not apply");
        Equal(0, room.PendingEnemyDamage.Count + room.PendingPlayerDamage.Count, "both buffers must clear");
    }),
    ("clear and restart discard old damage but preserve accepted hit sequence", () =>
    {
        var (room, player, enemy) = Setup();
        Check(Hit(room, player, enemy, 1), "initial hit rejected");
        RoomDamageSimulation.QueuePlayerDamage(room, player.Id, 10f);
        EnemySimulationRunner.ResetRoom(room);
        Equal(0, room.PendingEnemyDamage.Count + room.PendingPlayerDamage.Count, "reset must clear damage");
        Equal(1L, player.LastEnemyHitSequence, "restart must not reaccept old sequences");
    }),
    ("removed targets are skipped without stopping other targets", () =>
    {
        var (room, player, enemy) = Setup();
        Check(Hit(room, player, enemy, 1), "initial hit rejected");
        RoomDamageSimulation.QueuePlayerDamage(room, player.Id, 5f);
        room.Enemies.Remove(enemy.Id);
        RoomDamageSimulation.Resolve(room);
        Equal(95, player.CurrentHp, "missing enemy must not block player damage");
    }),
    ("invalid damage is ignored and large totals cannot overflow", () =>
    {
        var (room, player, _) = Setup();
        foreach (var damage in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            RoomDamageSimulation.QueuePlayerDamage(room, player.Id, damage);
        Equal(0, room.PendingPlayerDamage.Count, "invalid damage queued");
        player.CurrentHp = int.MaxValue;
        RoomDamageSimulation.QueuePlayerDamage(room, player.Id, int.MaxValue);
        RoomDamageSimulation.QueuePlayerDamage(room, player.Id, int.MaxValue);
        RoomDamageSimulation.Resolve(room);
        Check(player.IsDead && player.CurrentHp == 0, "overflow must not heal player");
    }),
    ("fixed tick resolves both sides before deciding wave defeat", () =>
    {
        var (room, player, enemy) = Setup();
        enemy.CurrentHp = 1;
        player.CurrentHp = 1;
        Check(Hit(room, player, enemy, 1), "lethal weapon hit rejected");
        var manager = Entity.Create<RoomManagerComponent>(scene);
        manager.Rooms.Add(room.Id, room);
        var clock = Entity.Create<MovementSimulationState>(scene);
        clock.ServerTick = 2;
        typeof(PlayerMovementSimulationRunner).GetMethod("RunSingleFixedTick", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, new object[] { manager, clock });
        Check(player.IsDead, "melee damage must settle in this tick");
        Equal(0, room.Enemies.Count, "weapon damage must settle in this tick");
        Equal(Room.WaveDefeatState, room.WaveState, "wave must observe settled player death");
    }),
    ("waiting and selecting rooms still accept members", () =>
    {
        foreach (var roomState in new[] { Room.WaitingState, Room.SelectingState })
        {
            var (room, _, _) = Setup();
            room.State = roomState;
            room.MaxPlayerCount = 4;
            var manager = Entity.Create<RoomManagerComponent>(scene);
            manager.Rooms.Add(room.Id, room);
            var session = Entity.Create<Fantasy.Network.Session>(scene);
            Check(manager.TryJoinRoom(session, room.Id, out var joined, out var player, out var error),
                "join before GameScene rejected");
            Equal(0u, error, "successful join error");
            Equal(room.Id, joined.Id, "joined room");
            Equal(2, room.Members.Count, "member added");
            Equal(room.Id, manager.RoomIdsBySessionId[session.Id], "session indexed");
            Check(!player.IsSettlementInputLocked, "new member must not inherit a settlement lock");
        }
    }),
    ("playing rooms reject late joins without changing members or session indexes", () =>
    {
        foreach (var waveState in new[] { Room.WavePlayingState, Room.WaveVictoryState, Room.WaveDefeatState })
        {
            var (room, _, _) = Setup();
            room.WaveState = waveState;
            room.MaxPlayerCount = 4;
            var manager = Entity.Create<RoomManagerComponent>(scene);
            manager.Rooms.Add(room.Id, room);
            var session = Entity.Create<Fantasy.Network.Session>(scene);
            Check(!manager.TryJoinRoom(session, room.Id, out var joined, out var player, out var error),
                "late join accepted");
            Equal(RoomErrorCode.AlreadyStarted, error, "late join error");
            Check(joined == null && player == null, "rejected join returned a member");
            Equal(1, room.Members.Count, "rejected join must not change members");
            Equal(0, manager.RoomIdsBySessionId.Count, "rejected join must not create a session index");
        }
    }),
    ("settlement clears cached movement and fixed ticks keep the player stationary", () =>
    {
        var (room, player, _) = Setup();
        player.InputMoveX = player.InputMoveZ = 1f;
        player.PendingUpgradeSelections = 1;
        UpgradeSettlementHelper.TryBegin(room);
        Check(player.IsSettlementInputLocked && !player.IsUpgradeReady, "upgrade must lock input");
        Equal(0f, player.InputMoveX, "opening upgrade must clear X");
        Equal(0f, player.InputMoveZ, "opening upgrade must clear Z");
        var manager = Entity.Create<RoomManagerComponent>(scene);
        manager.Rooms.Add(room.Id, room);
        var other = AddPlayer(room, 10);
        other.InputMoveX = 1f;
        player.InputMoveX = 1f; // 模拟进入结算前仍有残留方向。
        player.LastReceivedInputTick = 12;
        StepMovement(manager);
        Equal(0f, player.PositionX, "locked player moved");
        Equal(0f, player.InputMoveX, "fixed tick must discard cached input");
        Equal(12L, player.LastProcessedInputTick, "discarded input should be acknowledged");
        Check(other.PositionX > 0f, "one player's lock must not freeze an unlocked player");
    }),
    ("late movement packets cannot move a settling player and fresh input works after unlock", () =>
    {
        var (manager, room, player, session) = SetupSession();
        player.BeginSettlement();
        RunMessage(new C2G_PlayerInputMessageHandler(), session,
            new C2G_PlayerInputMessage { MoveX = 1f, MoveZ = 1f, InputTick = 41 });
        Equal(41L, player.LastReceivedInputTick, "locked input sequence must still advance");
        Equal(0f, player.InputMoveX, "locked packet X must be discarded");
        Equal(0f, player.InputMoveZ, "locked packet Z must be discarded");
        StepMovement(manager);
        Equal(0f, player.PositionX, "locked packet moved player");
        player.ResetSettlementState();
        RunMessage(new C2G_PlayerInputMessageHandler(), session,
            new C2G_PlayerInputMessage { MoveX = 1f, InputTick = 42 });
        StepMovement(manager);
        Check(player.PositionX > 0f, "movement did not resume after unlock");
    }),
    ("upgrade to shop and continue stay locked until the next wave", () =>
    {
        var (manager, room, player, session) = SetupSession();
        player.PendingUpgradeSelections = 1;
        UpgradeSettlementHelper.TryBegin(room);
        Check(player.IsSettlementInputLocked, "upgrade not locked");
        var cardId = player.UpgradeOptionCardIds[0];
        Check(UpgradeSettlementHelper.TrySelect(manager, session, cardId, out _, out _, out _, out _),
            "upgrade selection rejected while input locked");
        Check(player.IsShopOpen && player.IsSettlementInputLocked, "shop transition unlocked input");
        Check(ShopSettlementHelper.TryContinue(manager, session, out _, out _),
            "shop continue rejected while input locked");
        Check(player.IsSettlementInputLocked, "continue must stay locked until next wave");
        typeof(WaveSimulationRunner).GetMethod("Advance", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, new object[] { room });
        Check(!player.IsSettlementInputLocked, "next wave did not unlock input");
        Equal(0f, player.InputMoveX, "next wave must not restore old input");
        player.BeginSettlement();
        EnemySimulationRunner.ResetRoom(room);
        Check(!player.IsSettlementInputLocked, "new match did not clear settlement lock");
    }),
    ("settling players cannot attract or collect experience or gold even with queued pickup messages", () =>
    {
        var findAttracted = typeof(LootSnapshotBroadcastHelper).GetMethod("FindAttractedPlayer",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        foreach (var type in new[] { LootDropTypes.Experience, LootDropTypes.Gold })
        {
            var (_, room, player, session) = SetupSession();
            room.IsWaveEnded = true;
            player.NextLevelExperience = 10f;
            player.BeginSettlement();
            var drop = Entity.Create<LootDrop>(scene);
            var dropId = drop.Id;
            drop.DropType = type;
            drop.Value = 10f;
            room.LootDrops.Add(dropId, drop);
            Equal(0L, (long)findAttracted.Invoke(null, new object[] { room, drop })!, "locked attraction target");
            RunMessage(new C2G_PickupLootMessageHandler(), session,
                new C2G_PickupLootMessage { DropId = dropId });
            Check(room.LootDrops.ContainsKey(dropId), "locked pickup must not remove loot");
            Equal(0, player.PendingUpgradeSelections, "locked pickup created a late upgrade");
            Equal(0, player.Gold, "locked pickup awarded gold");
            player.ResetSettlementState();
            room.IsWaveEnded = false;
            Equal(player.Id, (long)findAttracted.Invoke(null, new object[] { room, drop })!, "unlocked attraction target");
            RunMessage(new C2G_PickupLootMessageHandler(), session,
                new C2G_PickupLootMessage { DropId = dropId });
            Check(!room.LootDrops.ContainsKey(dropId), "unlocked pickup failed");
            Equal(type == LootDropTypes.Experience ? 1 : 0, player.PendingUpgradeSelections, "experience reward");
            Equal(type == LootDropTypes.Gold ? 10 : 0, player.Gold, "gold reward");
        }
    })
};

foreach (var (name, run) in tests)
{
    run();
    Console.WriteLine($"PASS: {name}");
}
Console.WriteLine($"Combat regression: {tests.Length}/{tests.Length} passed.");

(Room Room, RoomPlayer Player, Enemy Enemy) Setup()
{
    var room = Entity.Create<Room>(scene);
    room.State = Room.PlayingState;
    return (room, AddPlayer(room, 10), AddEnemy(room));
}

(RoomManagerComponent Manager, Room Room, RoomPlayer Player, Fantasy.Network.Session Session) SetupSession()
{
    var (room, player, _) = Setup();
    var manager = scene.GetOrAddComponent<RoomManagerComponent>();
    var session = Entity.Create<Fantasy.Network.Session>(scene);
    player.SessionId = session.Id;
    manager.Rooms.Add(room.Id, room);
    manager.RoomIdsBySessionId.Add(session.Id, room.Id);
    return (manager, room, player, session);
}

static void StepMovement(RoomManagerComponent manager) =>
    typeof(PlayerMovementSimulationRunner).GetMethod("SimulatePlayingRooms", BindingFlags.Static | BindingFlags.NonPublic)!
        .Invoke(null, new object[] { manager });

static void RunMessage(object handler, Fantasy.Network.Session session, object message)
{
    var method = handler.GetType().GetMethod("Run",
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!;
    ((FTask)method.Invoke(handler, new[] { (object)session, message })!).GetAwaiter().GetResult();
}

RoomPlayer AddPlayer(Room room, int damage)
{
    var player = Entity.Create<RoomPlayer>(scene);
    player.MaxHp = player.CurrentHp = 100;
    player.MoveSpeed = MovementConstants.PlayerMoveSpeed;
    player.PickupRange = 2f;
    player.Weapons.Add(Weapon(LoadoutCatalog.StraightWeaponId, damage));
    room.Members.Add(player.Id, player);
    return player;
}

Enemy AddEnemy(Room room)
{
    var enemy = Entity.Create<Enemy>(scene);
    enemy.TypeId = EnemyTypes.Normal;
    enemy.MaxHp = enemy.CurrentHp = 100;
    enemy.PositionX = 0.5f;
    enemy.PositionZ = 0f;
    enemy.NextContactAttackTime = enemy.NextSpecialAttackTime = 0f;
    room.Enemies.Add(enemy.Id, enemy);
    return enemy;
}

void AddProjectile(Room room, RoomPlayer target, float damage)
{
    var projectile = Entity.Create<EnemyProjectile>(scene);
    projectile.TargetRoomPlayerId = target.Id;
    projectile.PositionX = projectile.PositionZ = 0f;
    projectile.VelocityX = projectile.VelocityZ = 0f;
    projectile.Damage = damage;
    projectile.RemainingLifetime = 1f;
    room.EnemyProjectiles.Add(projectile.Id, projectile);
}

static RoomWeaponState Weapon(string id, int damage) => new()
{
    WeaponId = id, AttackDamage = damage, DetectionSize = 10f, OrbitDistance = 5f, AttackRange = 10f
};

static C2G_EnemyHitMessage Message(Room room, Enemy enemy, long sequence, string? weapon = null) => new()
{
    RoomId = room.Id, EnemyId = enemy.Id, HitSequence = sequence,
    WeaponId = weapon ?? LoadoutCatalog.StraightWeaponId
};

static bool Hit(Room room, RoomPlayer player, Enemy enemy, long sequence, string? weapon = null) =>
    PlayerWeaponHitValidator.TryQueue(room, player, Message(room, enemy, sequence, weapon));

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message) =>
    Check(EqualityComparer<T>.Default.Equals(expected, actual), $"{message}: expected {expected}, actual {actual}");

// 测试夹具只启动内存 Scene 的框架组件，不启动服务器、定时器或数据库。
// 框架未公开这种初始化入口，反射仅用于此测试夹具和调用实际固定 Tick。
sealed class CombatTestScene : Scene
{
    public CombatTestScene()
    {
        Scene = this;
        Parent = this;
        Type = typeof(Scene);
        EntityIdFactory = new EntityIdFactory(99);
        RuntimeIdFactory = new RuntimeIdFactory(99);
        Id = EntityIdFactory.Create;
        RuntimeId = RuntimeIdFactory.Create(false);
        var context = new Fantasy.ThreadSynchronizationContext();
        typeof(Scene).GetProperty(nameof(ThreadSynchronizationContext))!.SetValue(this, context);
        var initialize = (FTask)typeof(Scene).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(this, null)!;
        var awaiter = initialize.GetAwaiter();
        var timeout = Stopwatch.StartNew();
        while (!awaiter.IsCompleted)
        {
            if (timeout.Elapsed > TimeSpan.FromSeconds(10)) throw new TimeoutException("Test Scene initialization timed out");
            context.Update();
            Thread.Sleep(1);
        }
        awaiter.GetResult();
    }
}
