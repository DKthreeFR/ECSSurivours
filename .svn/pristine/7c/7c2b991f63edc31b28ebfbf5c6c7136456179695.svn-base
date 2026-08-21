// 单张升级卡牌的纯 UI 数据，不包含 ECS Entity 或 Unity 对象引用。
//
// 这里故意不直接保存 UpgradeCardOption，因为 UpgradeCardOption 是 ECS
// 动态缓冲区元素，View 不应该知道 ECS 的存储形式。Bridge 会在读取 ECS
// 后创建本对象，View 只需要绑定这些已经适合显示的字段。
public sealed class UpgradeCardViewModel
{
    // 卡牌的稳定 ID，可用于日志、埋点或后续本地化查表。
    public string CardId { get; }
    public UnityEngine.Sprite Icon { get; }
    // 卡牌在界面上显示的名称。
    public string DisplayName { get; }
    // 普通属性卡或武器卡的描述文本。
    public string Description { get; }
    // 武器第一次获得时显示的基础说明。
    public string WeaponBaseDescription { get; }
    // 玩家已经拥有该武器时显示的升级说明。
    public string WeaponUpgradeDescription { get; }
    // 是否为武器卡，View 根据它决定显示哪一组说明区域。
    public bool IsWeaponCard { get; }
    // 玩家是否已经拥有该武器，用于区分“获得”和“升级”状态。
    public bool HasWeapon { get; }

    public UpgradeCardViewModel(
        string cardId,
        UnityEngine.Sprite icon,
        string displayName,
        string description,
        string weaponBaseDescription,
        string weaponUpgradeDescription,
        bool isWeaponCard,
        bool hasWeapon)
    {
        // 使用空字符串替代 null，避免 View 直接把 null 写入 TMP 文本组件。
        CardId = cardId ?? string.Empty;
        Icon = icon;
        DisplayName = displayName ?? string.Empty;
        Description = description ?? string.Empty;
        WeaponBaseDescription = weaponBaseDescription ?? string.Empty;
        WeaponUpgradeDescription = weaponUpgradeDescription ?? string.Empty;
        IsWeaponCard = isWeaponCard;
        HasWeapon = hasWeapon;
    }
}
