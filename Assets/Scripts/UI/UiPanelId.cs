using System.ComponentModel;
// UI 面板的稳定标识，避免用 GameObject 名称或具体预制体引用作为业务键。
//
// 懒加载器用它作为字典 key。这样即使以后替换面板预制体，
// UIManager 和 Bridge 也不需要跟着修改字符串名称。
public enum UiPanelId
{
    // MainScene 的主菜单面板，由 UIManager 控制显示和隐藏。
    MainMenu,
    Login,
    Register,
    Lobby,
    CreateRoom,
    Tip,
    // 单机或联机正式进入 GameScene 前的角色和武器选择面板。
    CharacterSelect,
    // 多人房间面板，第一次打开时从 YooAsset 加载。
    Room,
    // 波次结束时显示的属性四选一卡牌面板。
    UpgradeSelection,
    // 波次结束后的武器/道具商店面板。
    Shop,
    // 玩家生命、经验和等级等常驻信息。
    PlayerHud,
    // 当前波次、倒计时和生成进度。
    WaveHud,
    // Boss 出场时显示的 Boss 血条或状态。
    BossHud,
    // 暂停菜单。
    Pause,
    // 游戏内设置菜单。
    Setting,
    // 玩家死亡或对局结束后的结算面板。
    GameOver,
    // 本局胜利或复活次数耗尽后显示的重新开始面板。
    Restart,
    Friends,
    Chat,
    Init,
}
