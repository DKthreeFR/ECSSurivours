using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>本次四张卡的可重复资源接入入口；运行时不会包含 Editor 代码。</summary>
public static class CardExpansionSetup
{
    private const string WeaponFolder = "Assets/SO/LevelUpCard/WeaponCard/";
    private const string ItemFolder = "Assets/SO/LevelUpCard/ItemCard/";
    private const string ScenePath = "Assets/Scenes/MySubScene/EntityScene.unity";

    [MenuItem("Tools/Cards/Install 2026-10 Card Expansion")]
    public static void Run()
    {
        var shotgun = LoadOrCreate<ShotgunWeaponDefinitionSO>(WeaponFolder + "ShotgunWeaponDefinition.asset");
        shotgun.WeaponId = WeaponIds.ShotgunWeapon;
        shotgun.BulletAuthoring = AssetDatabase.LoadAssetAtPath<StraightBulletWeaponDefinitionSO>(
            WeaponFolder + "StraightBulletWeaponDefinition.asset").BulletAuthoring;
        shotgun.BulletAttackDamage = 50;
        shotgun.BulletMoveSpeed = 14f;
        shotgun.WeaponCooldown = 0.5f;
        shotgun.WeaponDetectionSize = 6f;
        EditorUtility.SetDirty(shotgun);
        var upgrade = LoadOrCreate<ShotgunWeaponUpgradeDefinitionSO>(WeaponFolder + "ShotgunWeaponUpgrade.asset");
        upgrade.BulletAttackDamageBonus = 10;
        upgrade.CooldownReduction = 0.05f;
        upgrade.DetectionSizeBonus = 0.5f;
        upgrade.BulletMoveSpeedBonus = 0f;
        EditorUtility.SetDirty(upgrade);

        var weaponCard = Card(WeaponFolder, "ShotgunWeapon", "破障霰弹枪", 30, "ShotgunWeapon.png");
        weaponCard.EffectType = UpgradeCardEffectType.Weapon;
        weaponCard.WeaponDefinition = shotgun;
        weaponCard.WeaponUpgradeDefinition = upgrade;
        weaponCard.Description = "五发近距散射";
        weaponCard.WeaponBaseDescription = "获得破障霰弹枪\n每次发射5枚弹丸，散射角40°\n单枚伤害{WeaponAttackDamage}\n弹速{WeaponBulletSpeed}\n冷却{WeaponCooldown}秒\n射程{WeaponDetectionSize}";
        weaponCard.WeaponUpgradeDescription = "升级破障霰弹枪\n单枚伤害{WeaponAttackDamageOld} → {WeaponAttackDamageNew}\n冷却{WeaponCooldownOld} → {WeaponCooldownNew}秒\n射程{WeaponDetectionSizeOld} → {WeaponDetectionSizeNew}\n弹丸数量5，散射角40°";
        EditorUtility.SetDirty(weaponCard);

        var vest = Item("ProtectiveVestItem", "防护背心", 25, "ProtectiveVestItem.png",
            "以速度换生存", "最大生命值+30\n移动速度-0.5", Effect(UpgradeAttributeType.MaxHealth, 30f), Effect(UpgradeAttributeType.MoveSpeed, -0.5f));
        var boots = Item("PowerBootsItem", "动力靴", 20, "PowerBootsItem.png",
            "机动与拾取强化", "移动速度+1\n拾取速度+1", Effect(UpgradeAttributeType.MoveSpeed, 1f), Effect(UpgradeAttributeType.PickupSpeed, 1f));
        var magnet = Item("MagneticCollectorItem", "磁力收集器", 20, "MagneticCollectorItem.png",
            "扩大回收范围", "拾取范围+1.5\n拾取速度+2", Effect(UpgradeAttributeType.PickupRange, 1.5f), Effect(UpgradeAttributeType.PickupSpeed, 2f));
        var cards = new[] { weaponCard, vest, boots, magnet };
        var table = AssetDatabase.LoadAssetAtPath<WeaponAndBulletSO>("Assets/SO/WeaponAndBullet/WeaponAndBulletSO.asset");
        if (!table.WeaponDefinitions.Contains(shotgun)) table.WeaponDefinitions.Add(shotgun);
        EditorUtility.SetDirty(table);

        foreach (var path in new[] { "Assets/Prefabs/Player/PlayerCore.prefab", "Assets/Prefabs/Player/Player.prefab",
                     "Assets/Prefabs/Player/PlayerTwo.prefab", "Assets/Prefabs/Player/RPlayer1.prefab" })
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var pool in root.GetComponentsInChildren<CardAuthoring>(true)) AddCards(pool, cards);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        const string panelPath = "Assets/Prefabs/UIPrefab/CharacterAndWeaponSelectPanel.prefab";
        var panel = PrefabUtility.LoadPrefabContents(panelPath);
        try
        {
            var selector = panel.GetComponent<CharacterAndWeaponSelectPanel>();
            if (!selector.allWeaponCards.Contains(weaponCard)) selector.allWeaponCards.Add(weaponCard);
            PrefabUtility.SaveAsPrefabAsset(panel, panelPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(panel); }

        var scene = SceneManager.GetSceneByPath(ScenePath);
        var wasLoaded = scene.IsValid() && scene.isLoaded;
        if (!wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var spawner in root.GetComponentsInChildren<PlayerSpawnAuthoring>(true))
            {
                if (!spawner.SelectableWeaponCards.Contains(weaponCard)) spawner.SelectableWeaponCards.Add(weaponCard);
                EditorUtility.SetDirty(spawner);
            }
            foreach (var pool in root.GetComponentsInChildren<CardAuthoring>(true)) AddCards(pool, cards);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Validate();
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static UpgradeCardDefinition Card(string folder, string id, string name, int price, string icon)
    {
        var path = "Assets/ArtRes/CardIcon/" + icon;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = false;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
        var card = LoadOrCreate<UpgradeCardDefinition>(folder + id + ".asset");
        card.CardId = id;
        card.DisplayName = name;
        card.Price = price;
        card.Icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (card.Icon == null) throw new InvalidOperationException("图标导入失败：" + path);
        return card;
    }

    private static UpgradeCardDefinition Item(string id, string name, int price, string icon,
        string summary, string description, params ItemAttributeEffectConfig[] effects)
    {
        var card = Card(ItemFolder, id, name, price, icon);
        card.EffectType = UpgradeCardEffectType.Item;
        card.Description = summary;
        card.ItemDescription = description;
        card.ItemEffects = new List<ItemAttributeEffectConfig>(effects);
        EditorUtility.SetDirty(card);
        return card;
    }

    private static ItemAttributeEffectConfig Effect(UpgradeAttributeType type, float value)
        => new ItemAttributeEffectConfig { AttributeType = type, AttributeValue = value };

    private static void AddCards(CardAuthoring pool, UpgradeCardDefinition[] cards)
    {
        foreach (var card in cards) if (!pool.UpgradeCards.Contains(card)) pool.UpgradeCards.Add(card);
        EditorUtility.SetDirty(pool);
    }

    [MenuItem("Tools/Cards/Validate 2026-10 Card Expansion")]
    public static void Validate()
    {
        var core = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/PlayerCore.prefab");
        var pool = core.GetComponent<CardAuthoring>().UpgradeCards;
        foreach (var id in new[] { "ShotgunWeapon", "ProtectiveVestItem", "PowerBootsItem", "MagneticCollectorItem" })
        {
            var card = pool.Find(value => value != null && value.CardId == id);
            if (card == null || card.Icon == null) throw new InvalidOperationException("核心卡池缺失卡牌或图标：" + id);
        }
        var shotgun = pool.Find(value => value != null && value.CardId == "ShotgunWeapon");
        if (!(shotgun.WeaponDefinition is ShotgunWeaponDefinitionSO) || shotgun.WeaponDefinition.BulletAuthoring == null)
            throw new InvalidOperationException("霰弹枪定义或弹丸预制体无效");
        var shopCount = pool.FindAll(card => card != null && card.EffectType != UpgradeCardEffectType.Attribute).Count;
        if (shopCount != 8) throw new InvalidOperationException("商店应包含八种卡牌，实际：" + shopCount);
        var selector = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Prefabs/UIPrefab/CharacterAndWeaponSelectPanel.prefab").GetComponent<CharacterAndWeaponSelectPanel>();
        if (!selector.allWeaponCards.Contains(shotgun)) throw new InvalidOperationException("选择面板未登记霰弹枪");
        var table = AssetDatabase.LoadAssetAtPath<WeaponAndBulletSO>("Assets/SO/WeaponAndBullet/WeaponAndBulletSO.asset");
        if (table.GetWeaponDefinition(WeaponIds.ShotgunWeapon) != shotgun.WeaponDefinition)
            throw new InvalidOperationException("武器总表未登记霰弹枪");
        var scene = SceneManager.GetSceneByPath(ScenePath);
        var wasLoaded = scene.IsValid() && scene.isLoaded;
        if (!wasLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        var foundSpawner = false;
        try
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var spawner in root.GetComponentsInChildren<PlayerSpawnAuthoring>(true))
                {
                    foundSpawner = true;
                    if (!spawner.SelectableWeaponCards.Contains(shotgun))
                        throw new InvalidOperationException("生成配置未登记霰弹枪");
                }
            if (!foundSpawner) throw new InvalidOperationException("SubScene 缺少玩家生成配置");
        }
        finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
        Directory.CreateDirectory("Temp/CardExpansion-20261027");
        File.WriteAllText("Temp/CardExpansion-20261027/unity-assets-verified.txt",
            "CardExpansionSetup.Validate passed: four cards/icons, eight shop cards, PlayerCore pool, weapon table, selection UI, scene spawner and bullet prefab.\n");
        Debug.Log("CARD_EXPANSION_ASSETS_OK");
    }
}
