using UnityEngine;

/// <summary>保存角色选择场景提交的单机临时选择。</summary>
public static class SinglePlayerSelectionState
{
    public static int CharacterIndex { get; private set; }
    public static string WeaponId { get; private set; } = string.Empty;

    /// <summary>保存当前选择，供下一场景的 ECS 生成系统读取。</summary>
    public static void Save(int characterIndex, string weaponId)
    {
        CharacterIndex = Mathf.Max(0, characterIndex);
        WeaponId = weaponId ?? string.Empty;
    }

    /// <summary>重新打开选择界面时从默认选项开始。</summary>
    public static void Reset()
    {
        CharacterIndex = 0;
        WeaponId = string.Empty;
    }
}
