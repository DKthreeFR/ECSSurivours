// 玩家属性面板所需的最小展示数据。属性升级面板和商店共用这一个 ViewModel。
public sealed class PlayerAttributeViewModel : UiViewModelBase
{
    public float MoveSpeed { get; private set; }
    public float PickupRange { get; private set; }
    public float PickupSpeed { get; private set; }
    public float MaxHealth { get; private set; }

    public void SetState(float moveSpeed, float pickupRange, float pickupSpeed, float maxHealth)
    {
        MoveSpeed = moveSpeed;
        PickupRange = pickupRange;
        PickupSpeed = pickupSpeed;
        MaxHealth = maxHealth;
        Show();
        NotifyPropertyChanged(string.Empty);
    }
}
