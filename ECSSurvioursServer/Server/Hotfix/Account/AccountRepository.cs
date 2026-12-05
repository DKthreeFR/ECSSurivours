using System;
using Fantasy.Async;
using Fantasy.Entitas;
using MongoDB.Driver;

namespace Fantasy;

/// <summary>账号数据库边界。Handler 不直接操作数据库，便于后续替换存储实现。</summary>
public static class AccountRepository
{
    private static bool indexReady;

    /// <summary>首次使用账号模块时创建唯一账号名索引；MongoDB 会自动创建集合。</summary>
    /// 检查 indexReady 后，利用 MongoDB 驱动为 AccountEntity 实体的 AccountName 字段创建一个升序的唯一索引。这确保了数据库中不会出现两个同名的账号。创建成功后，将标记设为 true。
    public static async FTask EnsureIndex(Scene scene)
    {
        if (indexReady) return;
        await scene.World.Database.CreateIndex<AccountEntity>(
            new object[] { Builders<AccountEntity>.IndexKeys.Ascending(account => account.AccountName) },
            new object[] { new CreateIndexOptions { Unique = true } });
        indexReady = true;
    }

    public static async FTask<AccountEntity?> Find(Scene scene, string accountName)
    {
        //返回第一条匹配的记录
        return await scene.World.Database.First<AccountEntity>(
            account => account.AccountName == accountName);
    }

    public static async FTask<AccountEntity?> FindById(Scene scene, long accountId)
    {
        return await scene.World.Database.Query<AccountEntity>(accountId, false, null, scene);
    }

    public static async FTask Save(Scene scene, AccountEntity account)
    {
        await scene.World.Database.Save(account);
    }
    
    //真正创建账号并写入数据库的方法
    public static async FTask<AccountEntity> Create(Scene scene, string userName,
        string accountName, string password)
    {
        var (hash, salt) = AccountPasswordHasher.Hash(password);
        var account = Entity.Create<AccountEntity>(scene);
        account.UserName = userName;
        account.AccountName = accountName;
        account.PasswordHash = hash;
        account.PasswordSalt = salt;
        account.CreatedAt = DateTime.UtcNow;
        await scene.World.Database.Insert(account);
        return account;
    }
}
