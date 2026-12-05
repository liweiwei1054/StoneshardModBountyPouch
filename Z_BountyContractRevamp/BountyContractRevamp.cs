using ModShardLauncher;
using ModShardLauncher.Mods;
using UndertaleModLib.Models;
using static UndertaleModLib.Models.UndertaleSprite;

namespace BountyContractRevamp;

// 「赏金钱袋」独立物品 mod。
// 兼容所有角色：开局任意角色都会自动获得一个赏金钱袋；
// 杀敌后自动把赏金塞进钱袋，最多堆到容器上限（沿用 o_inv_moneybag 的 stack_limit，
//
public partial class BountyContractRevamp : Mod
{
    private const string GoldContentTypeAsset = "asset_get_index(\"o_inv_gold_parent\")";
    private const string PlayerAsset = "o_player";
    private const string ConsumLootAsset = "o_consument_loot";
    private const string BountyLootAsset = "o_bounty_moneybag_loot";
    private const string BountyBasketAsset = "o_inv_bounty_basket";
    private const string BountyBasketLootAsset = "o_loot_bounty_basket";
    private const string BountyBasketRecipeKey = "bounty_basket_recipe";
    private const string BountyBasketRecipeObjectAsset = "o_inv_recipe_bounty_basket_recipe";
    private const string BountyBasketRecipeLootAsset = "o_loot_recipe_bounty_basket_recipe";
    private const string BountyShopContractAsset = "o_inv_bounty_shop_contract";
    private const string BountyShopContractLootAsset = "o_loot_bounty_shop_contract";
    private const string BountyCacheAsset = "o_inv_bounty_cache";
    private const string BountyCacheLootAsset = "o_loot_bounty_cache";
    private const string ArrowProjectileAsset = "o_arrow";
    private const string UpgradeActionKey = "BountyPouch_Upgrade";
    private const string BountyShopActionKey = "BountyShop_Open";
    private const string BountyCacheActionKey = "BountyCache_Open";

    public override string Author => "小毅【游戏版本：0.9.4.25】";
    public override string Name => "【赏金模式】-契约Ⅰ";
    public override string Description => "开局获得赏金钱袋，设置中可以设置困难程度。\n抖音号: xiaoyicewan8  QQ群: 647601977\n与原赏金模式二选一启用。";
    public override string Version => "2.1.11";
    public override string TargetVersion => "0.9.4.25";

    public override void PatchMod()
    {
        EnsureBountyVariantExclusive();
        Msl.AddMenu("赏金模式",
            new UIComponent(
                "是否开启赏金契约",
                "bounty_contract_enabled",
                UIComponentType.CheckBox,
                1,
                onlyInMainMenu: true),
            new UIComponent(
                "赏金钱袋是否可购买（热键8+F8）",
                "bounty_pouch_purchase_enabled",
                UIComponentType.CheckBox,
                0),
            new UIComponent(
                "赏金模式的困难程度",
                "bounty_difficulty",
                UIComponentType.ComboBox,
                new[] { "标准", "简单", "困难" },
                onlyInMainMenu: true));

        AddBountyDifficultyFunctions();
        PatchBountySettingsDefaults();
        AddBountyMoneybagObject();
        AddBountyBasketObject();
        AddBountyShopContractObject();
        AddBountyCacheObject();
        AddEnsureConsumDataFunction();
        AddBountyPouchUpgradeFunctions();
        AddBountyShopTradingFunctions();
        AddBountyShopFunctions();
        AddBountyCacheFunctions();
        AddBountyProgressFunctions();
        AddBountyCollectionFunctions();
        AddBountyCommissionFunctions();
        AddBountyCommissionJournalFunctions();
        AddBountyCommissionDialogueFunctions();
        AddBountyBlueprintPityFunctions();
        AddBountyBasketRecipeObject();
        AddBountyBasketLootObjects();
        AddBountyShopContractLootObject();
        AddBountyCacheLootObject();
        AddBountyMoneybagLootObject();
        ConfigureBountyMoneybagSprite();
        ConfigureBountyLootSprite();
        ConfigureBountyShopAvatarSprite();
        ConfigureBountyCacheSprites();
        ConfigureBountyContractSprites();
        ApplyBountyMoneybagEvents();
        ApplyBountyBasketEvents();
        ApplyBountyShopContractEvents();
        ApplyBountyCacheEvents();
        ApplyBountyBasketDropEvents();
        ApplyBountyShopContractDropEvent();
        ApplyBountyCacheDropEvent();
        PatchConsumLootReloadForBountyMoneybag();
        PatchInventoryCellParamForBountyMoneybag();
        PatchNestedBountyContainers();
        PatchBountyMoneybagQualityBackground();
        PatchScrIsBuyingForBountyMoneybag();
        PatchBountyEquipmentLifecycle();
        PatchBountyProgressHover();
        InjectBountyPouchUpgradeContextMenu();
        InjectBountyShopContextMenu();
        InjectBountyCommissionContextMenu();
        InjectBountyCommissionJournal();
        PatchBountyCommissionDialogue();
        InjectBountyCacheContextMenu();
        PatchBountyShopTradeLifecycle();
        PatchBountyShopTradePrices();
        PatchBountyShopTrading();
        PatchBountyShopRestockTime();
        AddBountyBasketCrafting();
        AddBountyHuntRewardFunction();
        HookEnemyDeathForBountyReward();
        InjectStartEquipment();
        AddBountyPouchPurchaseHotkey();
    }

    private static void EnsureBountyVariantExclusive()
    {
        var uiType = typeof(Mod).Assembly.GetType("ModShardLauncher.Controls.ModInfos");
        var ui = uiType?.GetField("Instance")?.GetValue(null);
        if (ui != null && uiType!.GetProperty("Mods")?.GetValue(ui) is IEnumerable<ModFile> mods
            && mods.Any(file => file.isEnabled && file.instance?.GetType().FullName == "BountyPouch.BountyPouch"))
            throw new InvalidOperationException("赏金模式-契约与赏金模式-契约改只能启用一个。请关闭旧版后重新保存模组。");
    }

    private static void AddBountyDifficultyFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_get_difficulty_multiplier()
            {
                // MSL initializes an unset ComboBox to ""0""; treat unknown values as Standard.
                if (!variable_global_exists(""bounty_difficulty""))
                    return 1
                if (global.bounty_difficulty == ""简单"")
                    return 2
                if (global.bounty_difficulty == ""困难"")
                    return 0.5
                return 1
            }
        ", "scr_bounty_get_difficulty_multiplier");

        Msl.AddFunction(@"
            function scr_bounty_get_chance()
            {
                return clamp(argument[0] * scr_bounty_get_difficulty_multiplier(), 0, 1)
            }
        ", "scr_bounty_get_chance");
    }

    private static void PatchBountySettingsDefaults()
    {
        Msl.AddFunction(@"
            function scr_bounty_settings_restore_defaults()
            {
                if (room == global.mainMenuRoom
                    || object_index != asset_get_index(""o_msl_menu_mod""))
                {
                    event_user(1)
                    return;
                }

                // MSL resets the whole section; preserve options restricted to the main menu.
                var _contract_enabled = global.bounty_contract_enabled
                var _difficulty = global.bounty_difficulty
                event_user(1)
                global.bounty_contract_enabled = _contract_enabled
                global.bounty_difficulty = _difficulty
                ini_open(""msl_menu_mod.ini"")
                ini_write_real(""赏金模式"", ""bounty_contract_enabled"", _contract_enabled)
                ini_write_string(""赏金模式"", ""bounty_difficulty"", _difficulty)
                ini_close()
            }
        ", "scr_bounty_settings_restore_defaults");

        Msl.LoadGML("gml_Object_o_settings_default_Other_10")
            .MatchFrom("event_user(1)")
            .ReplaceBy("scr_bounty_settings_restore_defaults()")
            .Save();
    }

    private static void PatchConsumLootReloadForBountyMoneybag()
    {
        Msl.LoadGML("gml_Object_o_consument_loot_Other_11")
            .MatchFrom("event_inherited()")
            .InsertAbove(@"
                if (variable_instance_exists(id, ""data"") && is_numeric(data) && ds_exists(data, ds_type_map))
                {
                    var _bp_idname = ds_map_find_value_ext(data, ""idName"", """")
                    if (_bp_idname == ""BountyMoneybag"")
                    {
                        var _bp_ensure = asset_get_index(""scr_bounty_pouch_item_ensure"")
                        if (_bp_ensure != -1)
                            script_execute(_bp_ensure, id)

                        var _bp_stack = ds_map_find_value_ext(data, ""Stack"", 0)
                        if (_bp_stack > 0)
                        {
                            if (global.language == 3)
                                name += ""（"" + string(_bp_stack) + ""）""
                            else
                                name += "" ("" + string(_bp_stack) + "")""
                            ds_map_replace(data, ""Name"", name)
                        }
                    }
                }
            ")
            .Save();
    }

    // 1) 注册对象，父类直接复用 vanilla 钱袋 o_inv_moneybag 的所有行为
    //   （container_type / contentType / cells_x_size / Draw 切帧 / stack_limit）。
    private static void AddBountyMoneybagObject()
    {
        Msl.AddObject(
            name: "o_inv_bounty_moneybag",
            parentName: "o_inv_moneybag",
            spriteName: "s_inv_bounty_pouch_lv1",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );
    }

    private static void AddBountyBasketObject()
    {
        Msl.AddObject(
            name: BountyBasketAsset,
            parentName: "o_inv_backpack_treasure",
            spriteName: "s_inv_largebackpack",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );
    }

    private static void AddBountyShopContractObject()
    {
        Msl.AddObject(
            name: BountyShopContractAsset,
            parentName: "o_inv_consum",
            spriteName: "s_inv_bounty_shop_contract",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );
    }

    private static void AddBountyCacheObject()
    {
        Msl.AddObject(
            name: BountyCacheAsset,
            parentName: "o_inv_consum_passive",
            spriteName: "s_inv_bounty_cache_lv1",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );
    }

    private static void AddBountyBasketRecipeObject()
    {
        UndertaleGameObject recipe = Msl.AddObject(
            name: BountyBasketRecipeObjectAsset,
            parentName: "o_inv_recipes_craft",
            spriteName: "s_inv_scheme_rope",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );

        recipe.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                // 父类会先按 recipe_bounty_basket_recipe 读取消耗品数据。
                var _bp_ensure_data = asset_get_index(""scr_bounty_pouch_ensure_consum_data"")
                if (_bp_ensure_data != -1)
                    script_execute(_bp_ensure_data)
                event_inherited()
                if (global.language == 3)
                    name = ""随机寻宝背包图纸""
                else
                    name = ""Random Treasure Backpack Schematic""
                ds_map_replace(data, ""Name"", name)
            ")
        );

        recipe.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 12, code: @"
                scr_bounty_pouch_ensure_consum_data()
                event_inherited()
                idName = ""recipe_bounty_basket_recipe""
                if (global.language == 3)
                    name = ""随机寻宝背包图纸""
                else
                    name = ""Random Treasure Backpack Schematic""
                ds_map_replace(data, ""idName"", idName)
                ds_map_replace(data, ""Name"", name)
            ")
        );
    }

    private static void AddBountyBasketLootObjects()
    {
        UndertaleGameObject basketLoot = Msl.AddObject(
            name: BountyBasketLootAsset,
            parentName: "o_loot_backpack_treasure",
            spriteName: "s_loot_largebackpack",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );

        basketLoot.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_bounty_basket"")
                number = 0
                is_container = true
                container_type = asset_get_index(""o_container_backpack_treasure"")
                contentType = asset_get_index(""o_inv_slot"")
                cells_x_size = 4
                cells_y_size = 3
            ")
        );

        basketLoot.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 11, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_bounty_basket"")
                if (variable_instance_exists(id, ""data"") && ds_exists(data, ds_type_map))
                {
                    var _bp_ensure = asset_get_index(""scr_bounty_pouch_item_ensure"")
                    if (_bp_ensure != -1)
                        script_execute(_bp_ensure, id)
                }
            ")
        );

        UndertaleGameObject recipeLoot = Msl.AddObject(
            name: BountyBasketRecipeLootAsset,
            parentName: ConsumLootAsset,
            spriteName: "s_loot_scheme",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );

        recipeLoot.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_recipe_bounty_basket_recipe"")
                number = 0
            ")
        );

        recipeLoot.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 11, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_recipe_bounty_basket_recipe"")
                if (variable_instance_exists(id, ""data"") && ds_exists(data, ds_type_map))
                {
                    if (global.language == 3)
                        name = ""随机寻宝背包图纸""
                    else
                        name = ""Random Treasure Backpack Schematic""
                    ds_map_replace(data, ""Name"", name)
                }
            ")
        );
    }

    private static void AddBountyShopContractLootObject()
    {
        UndertaleGameObject loot = Msl.AddObject(
            name: BountyShopContractLootAsset,
            parentName: ConsumLootAsset,
            spriteName: "s_loot_bounty_shop_contract",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );

        loot.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_bounty_shop_contract"")
                number = 0
            ")
        );

        loot.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 11, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_bounty_shop_contract"")
                var _shop_ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_shop_ensure != -1)
                    script_execute(_shop_ensure, id)
            ")
        );
    }

    private static void AddBountyCacheLootObject()
    {
        UndertaleGameObject loot = Msl.AddObject(
            name: BountyCacheLootAsset,
            parentName: ConsumLootAsset,
            spriteName: "s_loot_bounty_cache_lv1",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );

        loot.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_bounty_cache"")
                number = 0
            ")
        );

        loot.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 11, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_bounty_cache"")
                var _cache_ensure = asset_get_index(""scr_bounty_cache_item_ensure"")
                if (_cache_ensure != -1)
                    script_execute(_cache_ensure, id)
            ")
        );
    }

    private static void AddBountyMoneybagLootObject()
    {
        UndertaleGameObject loot = Msl.AddObject(
            name: BountyLootAsset,
            parentName: ConsumLootAsset,
            spriteName: "s_loot_bounty_pouch_lv1",
            isVisible: true,
            isPersistent: false,
            isAwake: true
        );

        loot.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                event_inherited()
                inv_object = asset_get_index(""o_inv_bounty_moneybag"")
                number = 0
                if (global.language == 3)
                    name = ""赏金钱袋""
                else
                    name = ""Bounty Pouch""
                if (variable_instance_exists(id, ""data"") && is_numeric(data) && ds_exists(data, ds_type_map))
                    ds_map_replace(data, ""Name"", name)
            ")
        );

        loot.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 11, code: @"
                if (variable_instance_exists(id, ""data"") && is_numeric(data) && ds_exists(data, ds_type_map))
                {
                    var _idname = ds_map_find_value_ext(data, ""idName"", """")
                    if (_idname == ""BountyMoneybag"")
                    {
                        var _ensure = asset_get_index(""scr_bounty_pouch_item_ensure"")
                        if (_ensure != -1)
                            script_execute(_ensure, id)

                        var _bounty_stack = ds_map_find_value_ext(data, ""Stack"", 0)
                        if (_bounty_stack > 0)
                        {
                            if (global.language == 3)
                                name += ""（"" + string(_bounty_stack) + ""）""
                            else
                                name += "" ("" + string(_bounty_stack) + "")""
                            ds_map_replace(data, ""Name"", name)
                        }
                    }
                }
                event_inherited()
            ")
        );
    }

    // 2) 仅在 Create 里覆盖名字 / idName，不动 stack_limit（自动跟随 vanilla 钱袋）。
    private static void ApplyBountyMoneybagEvents()
    {
        UndertaleGameObject bag = Msl.GetObject("o_inv_bounty_moneybag");
        bag.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                event_inherited()
                scr_bounty_pouch_ensure_consum_data()
                contentType = " + GoldContentTypeAsset + @"
                idName = ""BountyMoneybag""
                // 锁售价 8888：父类刚刚调 scr_consum_atr(""moneybag"") 写了 base_price，
                // 这里覆写成赏金钱袋的表价。price 会被 Step 每帧 = base_price。
                base_price = 8888
                price = base_price
                if (global.language == 3)
                {
                    name = ""赏金钱袋""
                    ds_map_replace(data, ""Name"", ""赏金钱袋"")
                    mid_text = ""击杀敌人时自动生成 ~y~赏金~/~""
                    desc = ""只要随身携带，击杀敌人时便会自动生成赏金，且会根据敌人的强度生成不同金额。""
                }
                else
                {
                    name = ""Bounty Pouch""
                    ds_map_replace(data, ""Name"", ""Bounty Pouch"")
                    mid_text = ""Automatically generates ~y~bounty~/~ from slain enemies""
                    desc = ""While carried, it automatically generates bounty from slain enemies, with the amount scaling to the enemy's strength.""
                }
                ds_map_replace(data, ""idName"", ""BountyMoneybag"")
                ds_map_replace(data, ""Colour"", make_colour_rgb(229, 193, 85))
                scr_bounty_pouch_item_ensure(id)
            ")
        );

        // 拾取时 o_floor_target_Other_10 会创建新的 o_inv_bounty_moneybag 并触发 event_user(2)（即 Other_12）。
        // 父类 o_inv_slot.Other_12 会调 scr_inventory_weapon_get_params，那个函数读 data["Metatype"]
        // 并 string_lower 之，钱袋数据里没有这个字段，于是崩。Vanilla 钱袋走 o_coin 路径绕开了它。
        // 这里给钱袋自身覆写 Other_12，只做必要的初始化。
        bag.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 12, code: @"
                empty = false
                scr_bounty_pouch_ensure_consum_data()
                idName = ""BountyMoneybag""
                contentType = " + GoldContentTypeAsset + @"
                // 同 Create：拾取后父类差不多会走这条路径，付运期性锁 base_price。
                base_price = 8888
                price = base_price
                if (global.language == 3)
                {
                    name = ""赏金钱袋""
                    mid_text = ""击杀敌人时自动生成 ~y~赏金~/~""
                    desc = ""只要随身携带，击杀敌人时便会自动生成赏金，且会根据敌人的强度生成不同金额。""
                    ds_map_replace(data, ""Name"", ""赏金钱袋"")
                }
                else
                {
                    name = ""Bounty Pouch""
                    mid_text = ""Automatically generates ~y~bounty~/~ from slain enemies""
                    desc = ""While carried, it automatically generates bounty from slain enemies, with the amount scaling to the enemy's strength.""
                    ds_map_replace(data, ""Name"", ""Bounty Pouch"")
                }
                ds_map_replace(data, ""idName"", ""BountyMoneybag"")
                ds_map_replace(data, ""Colour"", make_colour_rgb(229, 193, 85))
                scr_bounty_pouch_item_ensure(id)
                if (!is_new)
                {
                    identified = ds_map_find_value(data, ""identified"")
                    i_index_shift = ds_map_find_value_ext(data, ""index_shift"", 0)
                }
                i_index = image_index
                event_user(1)
            ")
        );

        // 原版读档会在 Create 后替换为存档 data，再执行 Alarm 0；不会经过 Other 12。
        // 因此必须在 Alarm 0 的父级恢复完成后，按存档中的 bp_level 立即刷新等级外观。
        bag.ApplyEvent(
            new MslEvent(eventType: EventType.Alarm, subtype: 0, code: @"
                event_inherited()
                scr_bounty_pouch_item_ensure(id)
            ")
        );

        // 钱袋系父类 o_inv_gold_parent 的 Other_25 是「把袋子拆成一堆金币撒地上」，
        // 拾取时直接进 player.gold —— 这不是我们要的（玩家会看到钱袋消失）。
        // 这里给赏金钱袋自身覆写 Other_25，改成走 o_inv_slot 普通物品掉落流程：
        // 通过 drop_script (scr_loot_drop) 生成 o_consument_loot，克隆 data，
        // 拾取后通过 idName 重建为同款钱袋回到背包。
        bag.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 25, code: @"
                var _id = noone
                var _is_dialogue_item = false

                if (instance_exists(o_player))
                {
                    var _drop_x = o_player.x
                    var _drop_y = o_player.y

                    if (variable_instance_exists(id, ""isNormalDropCoordinates"") && !isNormalDropCoordinates)
                    {
                        _drop_x = drop_x
                        _drop_y = drop_y
                    }
                    else
                    {
                        scr_actionsLogItem(""playerDropItems"", [scr_actionsLogGetName(" + PlayerAsset + @")], scr_actionsLogGetItemColorTag(scr_loot_color(id)), scr_loot_name(id))
                    }

                    with (o_dialogue)
                    {
                        if (other.id == item)
                            _is_dialogue_item = true
                    }

                    scr_item_select(false)

                    with (script_execute(drop_script, _drop_x, _drop_y, " + BountyLootAsset + @"))
                    {
                        _id = id
                        type = other.type
                        is_new = false
                        // o_consument_loot.Create 里 inv_object 是按对象名拼出来的，
                        // 对父类直接生成会拼成无效名导致拾取时 scr_guiCreateInteractive 拿不到正确对象。
                        // 这里强制指回我们自己的钱袋对象。
                        inv_object = asset_get_index(""o_inv_bounty_moneybag"")
                        data = __dsDebuggerMapDestroy(data)
                        data = ds_map_clone(other.data)
                        scr_bounty_pouch_item_ensure(id)
                        scr_item_set_stollen()
                        Material = other.Material
                        drop_gui_sound = other.drop_gui_sound

                        var _bounty_stack = ds_map_find_value_ext(data, ""Stack"", 0)
                        if(_bounty_stack > 0)
                        {
                            if (global.language == 3)
                                name += ""（"" + string(_bounty_stack) + ""）""
                            else
                                name += "" ("" + string(_bounty_stack) + "")""
                            ds_map_replace(data, ""Name"", name)
                        }

                        var _idname = ds_map_find_value(data, ""idName"")
                        sprite_index = scr_item_get_asset(_idname, ""loot_sprite"")
                        if (sprite_index == -4 || sprite_index == undefined)
                        {
                            var _bounty_level = ds_map_find_value_ext(data, ""bp_level"", 1)
                            if (_bounty_level == 1)
                                sprite_index = asset_get_index(""s_loot_bounty_pouch_lv1"")
                            else if (_bounty_level == 2)
                                sprite_index = asset_get_index(""s_loot_bounty_pouch_lv2"")
                            else if (_bounty_level == 3)
                                sprite_index = asset_get_index(""s_loot_bounty_pouch_lv3"")
                            else
                                sprite_index = asset_get_index(""s_loot_bounty_pouch_lv4"")
                        }

                        image_index = other.i_index
                        i_index = other.i_index
                        is_throw = other.is_throw
                        event_user(1)
                        base_price = other.base_price

                        // hover 卡片读 owner 的 mid_text/desc。data 已克隆，但实例字段需要单独同步，
                        // 否则地上的 o_consument_loot 显示 N/A。titleColor 由 data.Colour 自动接管。
                        if (global.language == 3)
                        {
                            mid_text = ""击杀敌人时自动生成 ~y~赏金~/~""
                            desc = ""只要随身携带，击杀敌人时便会自动生成赏金，且会根据敌人的强度生成不同金额。""
                        }
                        else
                        {
                            mid_text = ""Automatically generates ~y~bounty~/~ from slain enemies""
                            desc = ""While carried, it automatically generates bounty from slain enemies, with the amount scaling to the enemy's strength.""

                        }
                    }
                }

                scr_item_destroy(id, false)
                loot_object = _id

                if (_is_dialogue_item)
                {
                    with (o_dialogue)
                        item = _id
                }

                if (!forced_drop)
                    scr_allturn()
            ")
        );
    }

    private static void ApplyBountyBasketEvents()
    {
        UndertaleGameObject basket = Msl.GetObject(BountyBasketAsset);
        basket.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                // 父类背篓会按对象短名读取 consum_stat_data，必须先注册克隆数据。
                scr_bounty_pouch_ensure_consum_data()
                event_inherited()
                idName = ""bounty_basket""
                cells_x_size = 4
                cells_y_size = 3
                base_price = 24000
                price = base_price
                scr_bounty_pouch_item_ensure(id)
            ")
        );

        // 读档和拾取都会在恢复 data 后走 Other_12，再统一刷新本地化与容器属性。
        basket.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 12, code: @"
                event_inherited()
                scr_bounty_pouch_item_ensure(id)
            ")
        );

        basket.ApplyEvent(
            new MslEvent(eventType: EventType.Alarm, subtype: 0, code: @"
                event_inherited()
                scr_bounty_pouch_item_ensure(id)
            ")
        );
    }

    private static void ApplyBountyShopContractEvents()
    {
        UndertaleGameObject contract = Msl.GetObject(BountyShopContractAsset);
        contract.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                event_inherited()
                scr_bounty_pouch_ensure_consum_data()
                scr_consum_atr(""bounty_shop_contract"")
                idName = ""bounty_shop_contract""
                base_price = 0
                price = 0
                can_stack = false
                stack_limit = 1
                ds_map_set(data, ""idName"", idName)
                var _shop_runtime = asset_get_index(""scr_bounty_shop_runtime_init"")
                if (_shop_runtime != -1)
                    script_execute(_shop_runtime, id)
                var _shop_ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_shop_ensure != -1)
                    script_execute(_shop_ensure, id)
            ")
        );

        contract.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 12, code: @"
                event_inherited()
                var _shop_runtime = asset_get_index(""scr_bounty_shop_runtime_init"")
                if (_shop_runtime != -1)
                    script_execute(_shop_runtime, id)
                var _shop_ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_shop_ensure != -1)
                    script_execute(_shop_ensure, id)
            ")
        );

        contract.ApplyEvent(
            new MslEvent(eventType: EventType.Alarm, subtype: 0, code: @"
                event_inherited()
                var _shop_runtime = asset_get_index(""scr_bounty_shop_runtime_init"")
                if (_shop_runtime != -1)
                    script_execute(_shop_runtime, id)
                var _shop_ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_shop_ensure != -1)
                    script_execute(_shop_ensure, id)
            ")
        );
    }

    private static void ApplyBountyCacheEvents()
    {
        UndertaleGameObject cache = Msl.GetObject(BountyCacheAsset);
        cache.ApplyEvent(
            new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
                event_inherited()
                scr_bounty_pouch_ensure_consum_data()
                scr_consum_atr(""bounty_cache"")
                idName = ""bounty_cache""
                can_stack = false
                stack_limit = 1
                charge = 0
                delete_after_use = false
                can_equip = false
                image_speed = 0
                ds_map_set(data, ""idName"", idName)
                var _cache_ensure = asset_get_index(""scr_bounty_cache_item_ensure"")
                if (_cache_ensure != -1)
                    script_execute(_cache_ensure, id)
            ")
        );

        cache.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 12, code: @"
                event_inherited()
                var _cache_ensure = asset_get_index(""scr_bounty_cache_item_ensure"")
                if (_cache_ensure != -1)
                    script_execute(_cache_ensure, id)
            ")
        );

        cache.ApplyEvent(
            new MslEvent(eventType: EventType.Alarm, subtype: 0, code: @"
                event_inherited()
                var _cache_ensure = asset_get_index(""scr_bounty_cache_item_ensure"")
                if (_cache_ensure != -1)
                    script_execute(_cache_ensure, id)
            ")
        );
    }

    private static void ApplyBountyBasketDropEvents()
    {
        ApplyPersistentDropEvent(
            Msl.GetObject(BountyBasketAsset),
            BountyBasketLootAsset,
            BountyBasketAsset,
            "scr_bounty_pouch_item_ensure(id)");

        ApplyPersistentDropEvent(
            Msl.GetObject(BountyBasketRecipeObjectAsset),
            BountyBasketRecipeLootAsset,
            BountyBasketRecipeObjectAsset,
            @"if (global.language == 3)
                    name = ""随机寻宝背包图纸""
                else
                    name = ""Random Treasure Backpack Schematic""
                ds_map_replace(data, ""Name"", name)");
    }

    private static void ApplyBountyShopContractDropEvent()
    {
        ApplyPersistentDropEvent(
            Msl.GetObject(BountyShopContractAsset),
            BountyShopContractLootAsset,
            BountyShopContractAsset,
            @"var _shop_runtime = asset_get_index(""scr_bounty_shop_runtime_init"")
                if (_shop_runtime != -1)
                    script_execute(_shop_runtime, id)
                var _shop_ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_shop_ensure != -1)
                    script_execute(_shop_ensure, id)",
            preDropCode: @"
                var _shop_contract_to_drop = id
                var _shop_trade_to_close = noone
                with (o_trade_inventory)
                {
                    if (owner == _shop_contract_to_drop)
                        _shop_trade_to_close = id
                }",
            postDropCode: @"
                if (instance_exists(_shop_trade_to_close) && instance_exists(_id))
                {
                    _shop_trade_to_close.owner = _id
                    with (_shop_trade_to_close)
                        event_user(15)
                }");
    }

    private static void ApplyBountyCacheDropEvent()
    {
        ApplyPersistentDropEvent(
            Msl.GetObject(BountyCacheAsset),
            BountyCacheLootAsset,
            BountyCacheAsset,
            "",
            @"var _cache_ensure = asset_get_index(""scr_bounty_cache_item_ensure"")
                if (_cache_ensure != -1)
                    script_execute(_cache_ensure, id)");
    }

    private static void ApplyPersistentDropEvent(
        UndertaleGameObject item,
        string lootObjectAsset,
        string inventoryObjectAsset,
        string restoreCode,
        string finalRestoreCode = "",
        string preDropCode = "",
        string postDropCode = "")
    {
        item.ApplyEvent(
            new MslEvent(eventType: EventType.Other, subtype: 25, code: @"
                var _id = noone
                var _is_dialogue_item = false
                " + preDropCode + @"

                if (instance_exists(o_player))
                {
                    var _drop_x = o_player.x
                    var _drop_y = o_player.y

                    if (variable_instance_exists(id, ""isNormalDropCoordinates"") && !isNormalDropCoordinates)
                    {
                        _drop_x = drop_x
                        _drop_y = drop_y
                    }
                    else
                    {
                        scr_actionsLogItem(""playerDropItems"", [scr_actionsLogGetName(" + PlayerAsset + @")], scr_actionsLogGetItemColorTag(scr_loot_color(id)), scr_loot_name(id))
                    }

                    with (o_dialogue)
                    {
                        if (other.id == item)
                            _is_dialogue_item = true
                    }

                    scr_item_select(false)

                    with (script_execute(drop_script, _drop_x, _drop_y, asset_get_index(""" + lootObjectAsset + @""")))
                    {
                        _id = id
                        type = other.type
                        is_new = false
                        inv_object = asset_get_index(""" + inventoryObjectAsset + @""")
                        data = __dsDebuggerMapDestroy(data)
                        data = ds_map_clone(other.data)
                        scr_item_set_stollen()
                        Material = other.Material
                        drop_gui_sound = other.drop_gui_sound
                        i_index = other.i_index
                        is_throw = other.is_throw
                        base_price = other.base_price
                        mid_text = other.mid_text
                        desc = other.desc
                        " + restoreCode + @"
                        event_user(1)
                        sprite_index = object_get_sprite(object_index)
                        image_index = 0
                        i_index = 0
                        " + finalRestoreCode + @"
                    }
                }
                " + postDropCode + @"

                scr_item_destroy(id, false)
                loot_object = _id

                if (_is_dialogue_item)
                {
                    with (o_dialogue)
                        item = _id
                }

                if (!forced_drop)
                    scr_allturn()
            ")
        );
    }

    // 2.5) 把 BountyMoneybag 注册进 global.consum_stat_data：直接克隆 vanilla "moneybag"
    //      那一行，保证 scr_is_buying / scr_consum_atr / 任何按 idName 查 consum_stat_data
    //      的脚本都能拿到完整字段（tags / Price / Material / Weight / purse / ...）。
    //      做成 helper 而不是 textLoader 注入，可绕开大表 MatchFrom 风险；幂等，可被任意时机调用。
    //      在钱袋 Create / Other_12 的 event_inherited() 之后立刻 ensure 一次。
    private static void AddEnsureConsumDataFunction()
    {
        Msl.AddFunction(@"
            function scr_bounty_pouch_ensure_consum_data()
            {
                if (!variable_global_exists(""consum_stat_data""))
                    return;
                if (!ds_exists(global.consum_stat_data, ds_type_map))
                    return;
                if (!ds_map_exists(global.consum_stat_data, ""moneybag""))
                    return;

                var _src = ds_map_find_value(global.consum_stat_data, ""moneybag"")
                if (!ds_exists(_src, ds_type_map))
                    return;

                if (!ds_map_exists(global.consum_stat_data, ""BountyMoneybag""))
                {
                    var _pouch_clone = ds_map_clone(_src)
                    // 赏金容器只是外观上有标价，实际由 scr_is_buying 拦截出售。
                    ds_map_replace(_pouch_clone, ""Price"", 8888)
                    ds_map_add_map(global.consum_stat_data, ""BountyMoneybag"", _pouch_clone)
                }

                if (!ds_map_exists(global.consum_stat_data, ""bounty_basket"")
                    && ds_map_exists(global.consum_stat_data, ""backpack_treasure""))
                {
                    var _basket_src = ds_map_find_value(global.consum_stat_data, ""backpack_treasure"")
                    if (ds_exists(_basket_src, ds_type_map))
                    {
                        var _basket_clone = ds_map_clone(_basket_src)
                        ds_map_replace(_basket_clone, ""Price"", 24000)
                        ds_map_add_map(global.consum_stat_data, ""bounty_basket"", _basket_clone)
                    }
                }

                if (!ds_map_exists(global.consum_stat_data, ""recipe_bounty_basket_recipe"")
                    && ds_map_exists(global.consum_stat_data, ""recipe_rope""))
                {
                    var _recipe_src = ds_map_find_value(global.consum_stat_data, ""recipe_rope"")
                    if (ds_exists(_recipe_src, ds_type_map))
                    {
                        var _recipe_clone = ds_map_clone(_recipe_src)
                        ds_map_replace(_recipe_clone, ""Price"", 5000)
                        ds_map_add_map(global.consum_stat_data, ""recipe_bounty_basket_recipe"", _recipe_clone)
                    }
                }

                if (!ds_map_exists(global.consum_stat_data, ""bounty_shop_contract"")
                    && ds_map_exists(global.consum_stat_data, ""recipe_rope""))
                {
                    var _shop_src = ds_map_find_value(global.consum_stat_data, ""recipe_rope"")
                    if (ds_exists(_shop_src, ds_type_map))
                    {
                        var _shop_clone = ds_map_clone(_shop_src)
                        ds_map_replace(_shop_clone, ""Price"", 0)
                        ds_map_add_map(global.consum_stat_data, ""bounty_shop_contract"", _shop_clone)
                    }
                }

                if (!ds_map_exists(global.consum_stat_data, ""bounty_cache"")
                    && ds_map_exists(global.consum_stat_data, ""recipe_rope""))
                {
                    var _cache_src = ds_map_find_value(global.consum_stat_data, ""recipe_rope"")
                    if (ds_exists(_cache_src, ds_type_map))
                    {
                        var _cache_clone = ds_map_clone(_cache_src)
                        ds_map_replace(_cache_clone, ""Price"", 1000)
                        ds_map_replace(_cache_clone, ""Cat"", ""treasure"")
                        ds_map_replace(_cache_clone, ""Subcat"", """")
                        ds_map_replace(_cache_clone, ""tier"", 1)
                        ds_map_add_map(global.consum_stat_data, ""bounty_cache"", _cache_clone)
                    }
                }
            }
        ", "scr_bounty_pouch_ensure_consum_data");
    }

    // 2.6) 四级成长系统：每次重新装满后解锁升级；状态随物品 data 保存。
    //      旧版 bp_upgraded=true 自动迁移为二级。
    private static void AddBountyPouchUpgradeFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_pouch_get_item()
            {
                var _target = argument[0]
                if (!instance_exists(_target))
                    return -4

                var _item = _target
                if (variable_instance_exists(_item, ""children"") && instance_exists(_item.children))
                    _item = _item.children

                if (!instance_exists(_item))
                    return -4
                if (!variable_instance_exists(_item, ""data""))
                    return -4
                if (!is_numeric(_item.data) || !ds_exists(_item.data, ds_type_map))
                    return -4

                return _item
            }
        ", "scr_bounty_pouch_get_item");

        Msl.AddFunction(@"
            function scr_bounty_pouch_migrate_basket_layout()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                if (_get_item == -1)
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item)
                    || _item.object_index != asset_get_index(""o_inv_bounty_basket""))
                    return false
                if (ds_map_find_value_ext(_item.data, ""bp_basket_layout"", 0) >= 2)
                    return true

                var _old_list = ds_map_find_value_ext(_item.data, ""lootList"", -4)
                if (!ds_exists(_old_list, ds_type_list))
                {
                    ds_map_set(_item.data, ""bp_basket_layout"", 2)
                    return true
                }

                var _new_list = __dsDebuggerListCreate()
                var _migrated = true
                for (var _i = 0; _i < ds_list_size(_old_list); _i++)
                {
                    var _entry = ds_list_find_value(_old_list, _i)
                    if (!ds_exists(_entry, ds_type_list))
                    {
                        _migrated = false
                        break
                    }

                    var _object_name = ds_list_find_value(_entry, 0)
                    var _object = asset_get_index(_object_name)
                    var _entry_data = ds_list_find_value(_entry, 1)
                    var _charge = ds_list_find_value(_entry, 5)
                    var _stack = ds_list_find_value(_entry, 6)
                    if (_object == -1 || !ds_exists(_entry_data, ds_type_map))
                    {
                        _migrated = false
                        break
                    }

                    var _added = false
                    with (_item)
                        _added = scr_container_add_new_item(_object, _stack, _charge, _new_list, false, -4, _entry_data)
                    if (!_added)
                    {
                        _migrated = false
                        break
                    }

                    var _new_entry = ds_list_find_value(_new_list, ds_list_size(_new_list) - 1)
                    if (ds_exists(_new_entry, ds_type_list))
                        ds_list_set(_new_entry, 4, ds_list_find_value(_entry, 4))
                }

                if (!_migrated)
                {
                    __dsDebuggerListDestroy(_new_list)
                    return false
                }

                ds_map_change_list(_item.data, ""lootList"", _new_list)
                ds_map_set(_item.data, ""bp_basket_layout"", 2)
                return true
            }
        ", "scr_bounty_pouch_migrate_basket_layout");

        Msl.AddFunction(@"
            function scr_bounty_pouch_item_ensure()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                if (_get_item == -1)
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item))
                    return false

                var _idName = ds_map_find_value_ext(_item.data, ""idName"", """")
                // 早期存档可能沿用父类 idName；自定义对象身份比旧 data 更可靠。
                if (_item.object_index == asset_get_index(""o_inv_bounty_basket""))
                    _idName = ""bounty_basket""
                else if (_item.object_index == asset_get_index(""o_inv_bounty_moneybag""))
                    _idName = ""BountyMoneybag""
                if (_idName == ""bounty_basket"")
                {
                    var _migrate_layout = asset_get_index(""scr_bounty_pouch_migrate_basket_layout"")
                    if (_migrate_layout != -1)
                        script_execute(_migrate_layout, _item)

                    with (_item)
                    {
                        idName = ""bounty_basket""
                        ds_map_replace(data, ""idName"", ""bounty_basket"")
                        contentType = asset_get_index(""o_inv_slot"")
                        cells_x_size = 4
                        cells_y_size = 3
                        base_price = 24000
                        price = base_price
                        additional_category = ""BountyBasket""

                        var _wear_suffix = scr_atr(""sexKey"") == ""Female"" ? ""_female"" : """"
                        char_sprite = asset_get_index(""s_char_backpack_treasure"" + _wear_suffix)
                        if (!sprite_exists(char_sprite))
                            char_sprite = asset_get_index(""s_char_backpack_treasure"")
                        char_upper_sprite = asset_get_index(""s_char_upper_backpack_treasure"" + _wear_suffix)
                        if (!sprite_exists(char_upper_sprite))
                            char_upper_sprite = asset_get_index(""s_char_upper_backpack_treasure"")

                        if (global.language == 3)
                        {
                            name = ""随机寻宝背包""
                            mid_text = ""击杀敌人后，背包中偶尔会出现非任务 ~y~贵重物品~/~。"" + chr(10)
                                + ""Boss等级越高，越容易生成基础价格更高的物品。""
                            desc = ""这是作者最喜欢的背包，上面刻着 未完待续 等字样，可能还会有更多的更新吧？有一点需要注意，就是不要把赏金钱袋放到这个背包里哦！""
                        }
                        else
                        {
                            name = ""Random Treasure Backpack""
                            mid_text = ""Slain enemies may leave a non-quest ~y~valuable~/~ in this backpack."" + chr(10)
                                + ""Higher-tier bosses are more likely to generate items with a higher base price.""
                            desc = ""This is the author's favorite backpack. The words To Be Continued are carved into it, suggesting there may be more updates to come.""
                        }

                        ds_map_replace(data, ""Name"", name)
                        ds_map_replace(data, ""Colour"", make_colour_rgb(229, 193, 85))
                        ds_map_set(data, ""bp_schema_version"", 2)
                    }
                    return true
                }
                if (_idName != ""BountyMoneybag"")
                    return false

                var _legacy_upgraded = ds_map_find_value_ext(_item.data, ""bp_upgraded"", false)
                var _level = ds_map_find_value_ext(_item.data, ""bp_level"", _legacy_upgraded ? 2 : 1)
                _level = clamp(round(_level), 1, 4)
                if (!ds_map_exists(_item.data, ""bp_level""))
                    ds_map_add(_item.data, ""bp_level"", _level)
                else
                    ds_map_replace(_item.data, ""bp_level"", _level)

                if (!ds_map_exists(_item.data, ""bp_upgraded""))
                    ds_map_add(_item.data, ""bp_upgraded"", _level >= 2)
                else
                    ds_map_replace(_item.data, ""bp_upgraded"", _level >= 2)
                if (!ds_map_exists(_item.data, ""bp_upgrade_ready""))
                    ds_map_add(_item.data, ""bp_upgrade_ready"", false)
                if (!ds_map_exists(_item.data, ""bp_full_amount""))
                    ds_map_add(_item.data, ""bp_full_amount"", 0)
                // 1.3.6 起只接受实际入袋失败产生的满袋确认。旧版按错误容量阈值
                // 得到的 ready 状态在首次迁移时清除，避免误升级并清空未满的钱袋。
                if (!ds_map_exists(_item.data, ""bp_ready_mode""))
                {
                    ds_map_add(_item.data, ""bp_ready_mode"", 1)
                    ds_map_replace(_item.data, ""bp_upgrade_ready"", false)
                    ds_map_replace(_item.data, ""bp_full_amount"", 0)
                }
                // 老存档缺少该字段时视为当前内容已处理，避免仅因升级模组而清空钱袋。
                if (!ds_map_exists(_item.data, ""bp_cleared_level""))
                    ds_map_add(_item.data, ""bp_cleared_level"", _level)

                var _cleared_level = ds_map_find_value_ext(_item.data, ""bp_cleared_level"", 0)
                if (_level > 1 && _cleared_level < _level)
                {
                    var _clear_fn = asset_get_index(""scr_bounty_pouch_clear_contents"")
                    if (_clear_fn != -1 && script_execute(_clear_fn, _item))
                    {
                        ds_map_replace(_item.data, ""bp_cleared_level"", _level)
                        ds_map_replace(_item.data, ""bp_upgrade_ready"", false)
                    }
                }

                var _ready = ds_map_find_value_ext(_item.data, ""bp_upgrade_ready"", false)
                if (_level >= 4 && _ready)
                {
                    _ready = false
                    ds_map_replace(_item.data, ""bp_upgrade_ready"", false)
                }

                with (_item)
                {
                    idName = ""BountyMoneybag""
                    ds_map_replace(data, ""idName"", ""BountyMoneybag"")
                    var _shop_prices = [10000, 16000, 25000, 50000]
                    base_price = _shop_prices[_level - 1]
                    price = base_price
                    if (_level >= 4)
                    {
                        contentType = asset_get_index(""o_inv_slot"")
                        additional_category = ""BountyRandomPouch""
                    }
                    else
                    {
                        contentType = asset_get_index(""o_inv_gold_parent"")
                        // 地面掉落实例不保证继承该字段，直接赋值可同时完成初始化与降级清理。
                        additional_category = """"
                    }

                    if (global.language == 3)
                    {
                        if (_level == 1)
                        {
                            name = ""赏金钱袋""
                            mid_text = ""只要随身携带，击杀敌人时便会自动生成 ~y~赏金~/~。"" + chr(10) + ""装满金币后可升级为 ~y~爆金钱袋~/~。"" + chr(10)
                            desc = ""这个钱袋是作者在游玩暮落射手-凯薇恩时，因为打副本后总是没有金币购买箭矢，而创作出来的。这样应该就不会再缺金币了。""
                        }
                        else if (_level == 2)
                        {
                            name = ""爆金钱袋""
                            mid_text = ""只要随身携带，击杀敌人时会自动生成更多的 ~y~赏金~/~。"" + chr(10) + ""装满金币后可升级为 ~y~古币钱袋~/~。"" + chr(10)
                            desc = ""作者觉得角色居然装满了赏金钱袋，那么升级后就应该奖励更多倍率的赏金。""
                        }
                        else if (_level == 3)
                        {
                            name = ""古币钱袋""
                            mid_text = ""击杀敌人时，可能生成金币，也可能生成 ~y~古代钱币~/~。"" + chr(10) + ""装满古代钱币后可升级为 ~y~随机钱袋~/~。"" + chr(10)
                            desc = ""应该没人会喜欢这个阴沉的灰色袋子吧，至少作者是这么认为。""
                        }
                        else
                        {
                            name = ""随机钱袋""
                            mid_text = ""击杀敌人时，可能生成金币或占一格的非任务 ~y~贵重物品~/~；"" + chr(10) + ""Boss等级越高，越容易生成基础价格更高的物品。贵重物品奖励偶尔会替换为 ~y~隐藏物品~/~。""
                            desc = ""如果路人捡到了这个袋子，肯定会笑得合不拢嘴。""
                        }
                    }
                    else
                    {
                        if (_level == 1)
                        {
                            name = ""Bounty Pouch""
                            mid_text = ""While carried, slain enemies automatically generate ~y~bounty~/~."" + chr(10) + ""Fill it with crowns to upgrade to a ~y~Goldburst Pouch~/~."" + chr(10)
                            desc = ""Xiaoyi created this pouch while playing Duskfall Archer - Kaiwen, after repeatedly finishing dungeons without enough crowns to buy arrows. This should put an end to that problem.""
                        }
                        else if (_level == 2)
                        {
                            name = ""Goldburst Pouch""
                            mid_text = ""While carried, slain enemies automatically generate more ~y~bounty~/~."" + chr(10) + ""Fill it with crowns to upgrade to an ~y~Ancient Coin Pouch~/~."" + chr(10)
                            desc = ""Xiaoyi decided that anyone who managed to fill the Bounty Pouch deserved a higher bounty multiplier after upgrading it.""
                        }
                        else if (_level == 3)
                        {
                            name = ""Ancient Coin Pouch""
                            mid_text = ""Slain enemies may generate crowns and ~y~Ancient Coins~/~."" + chr(10) + ""Fill it with Ancient Coins to upgrade to a ~y~Random Pouch~/~."" + chr(10)
                            desc = ""No one could possibly like this gloomy gray pouch. At least, that is what Xiaoyi thinks.""
                        }
                        else
                        {
                            name = ""Random Pouch""
                            mid_text = ""Slain enemies may generate crowns and a 1x1 non-quest ~y~valuable~/~;"" + chr(10) + ""higher-tier bosses favor higher base prices. Valuable rewards may become a ~y~hidden item~/~.""
                            desc = ""Any passerby who found this pouch would surely be grinning from ear to ear.""
                        }
                    }

                    if (_level < 4)
                    {
                        var _progress_fn = asset_get_index(""scr_bounty_revamp_upgrade_progress"")
                        if (_progress_fn != -1)
                            mid_text += script_execute(_progress_fn, id)
                    }

                    ds_map_replace(data, ""Name"", name)
                    ds_map_replace(data, ""Colour"", make_colour_rgb(229, 193, 85))
                    ds_map_set(data, ""bp_schema_version"", 2)

                    if (_level == 1)
                        s_index = asset_get_index(""s_inv_bounty_pouch_lv1"")
                    else if (_level == 2)
                        s_index = asset_get_index(""s_inv_bounty_pouch_lv2"")
                    else if (_level == 3)
                        s_index = asset_get_index(""s_inv_bounty_pouch_lv3"")
                    else
                        s_index = asset_get_index(""s_inv_bounty_pouch_lv4"")
                }

                return true
            }
        ", "scr_bounty_pouch_item_ensure");

        Msl.AddFunction(@"
            function scr_bounty_pouch_should_show_upgrade()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                var _ensure = asset_get_index(""scr_bounty_pouch_item_ensure"")
                if (_get_item == -1 || _ensure == -1)
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item) || !script_execute(_ensure, _item))
                    return false
                if (ds_map_find_value_ext(_item.data, ""idName"", """") != ""BountyMoneybag"")
                    return false
                if (!variable_instance_exists(_item, ""slotDestroyed"") || _item.slotDestroyed)
                    return false
                return ds_map_find_value_ext(_item.data, ""bp_level"", 1) < 4
            }
        ", "scr_bounty_pouch_should_show_upgrade");

        Msl.AddFunction(@"
            function scr_bounty_pouch_get_content_amount()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                if (_get_item == -1)
                    return 0
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item))
                    return 0

                var _amount = 0
                if (variable_instance_exists(_item, ""is_open"") && _item.is_open
                    && variable_instance_exists(_item, ""container_id"") && instance_exists(_item.container_id))
                {
                    var _container = _item.container_id
                    with (o_inv_slot)
                    {
                        if (owner == _container)
                        {
                            var _item_amount = 1
                            if (variable_instance_exists(id, ""stack"") && is_real(stack) && stack > 0)
                                _item_amount = stack
                            _amount += _item_amount
                        }
                    }
                }
                else
                {
                    var _loot = ds_map_find_value_ext(_item.data, ""lootList"", -4)
                    if (ds_exists(_loot, ds_type_list))
                    {
                        for (var _i = 0; _i < ds_list_size(_loot); _i++)
                        {
                            var _entry = ds_list_find_value(_loot, _i)
                            if (!ds_exists(_entry, ds_type_list))
                                continue
                            var _stack = ds_list_find_value(_entry, 6)
                            if (is_real(_stack) && _stack > 0)
                                _amount += _stack
                            else
                                _amount += 1
                        }
                    }
                }
                return _amount
            }
        ", "scr_bounty_pouch_get_content_amount");

        Msl.AddFunction(@"
            function scr_bounty_pouch_has_only_required_currency()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                if (_get_item == -1)
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item))
                    return false

                var _level = ds_map_find_value_ext(_item.data, ""bp_level"", 1)
                if (_level >= 4)
                    return false
                var _required_object = asset_get_index(""o_inv_gold"")
                if (_level == 3)
                    _required_object = asset_get_index(""o_inv_old_coin"")
                if (_required_object == -1)
                    return false
                var _required_name = object_get_name(_required_object)
                var _found = false
                var _valid = true

                if (variable_instance_exists(_item, ""is_open"") && _item.is_open
                    && variable_instance_exists(_item, ""container_id"") && instance_exists(_item.container_id))
                {
                    var _container = _item.container_id
                    with (o_inv_slot)
                    {
                        if (owner == _container)
                        {
                            _found = true
                            if (object_index != _required_object)
                                _valid = false
                        }
                    }
                }
                else
                {
                    var _loot = ds_map_find_value_ext(_item.data, ""lootList"", -4)
                    if (ds_exists(_loot, ds_type_list))
                    {
                        for (var _i = 0; _i < ds_list_size(_loot); _i++)
                        {
                            var _entry = ds_list_find_value(_loot, _i)
                            if (!ds_exists(_entry, ds_type_list))
                                continue
                            _found = true
                            if (ds_list_find_value(_entry, 0) != _required_name)
                            {
                                _valid = false
                                break
                            }
                        }
                    }
                }
                return _found && _valid
            }
        ", "scr_bounty_pouch_has_only_required_currency");

        Msl.AddFunction(@"
            function scr_bounty_pouch_clear_contents()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                if (_get_item == -1)
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item))
                    return false

                if (variable_instance_exists(_item, ""is_open"") && _item.is_open
                    && variable_instance_exists(_item, ""container_id"") && instance_exists(_item.container_id))
                {
                    var _container = _item.container_id
                    with (o_inv_slot)
                    {
                        if (owner == _container)
                            scr_item_destroy(id)
                    }
                }
                else
                {
                    var _loot = ds_map_find_value_ext(_item.data, ""lootList"", -4)
                    if (ds_exists(_loot, ds_type_list))
                    {
                        for (var _i = ds_list_size(_loot) - 1; _i >= 0; _i--)
                        {
                            var _entry = ds_list_find_value(_loot, _i)
                            if (ds_exists(_entry, ds_type_list))
                            {
                                __dsDebuggerListDestroy(_entry)
                                ds_list_delete(_loot, _i)
                            }
                        }
                    }
                }

                if (ds_map_exists(_item.data, ""Stack""))
                    ds_map_replace(_item.data, ""Stack"", 0)
                if (ds_map_exists(_item.data, ""bp_full_amount""))
                    ds_map_replace(_item.data, ""bp_full_amount"", 0)
                return true
            }
        ", "scr_bounty_pouch_clear_contents");

        Msl.AddFunction(@"
            function scr_bounty_pouch_saved_list_has_object()
            {
                var _loot_list = argument[0]
                var _target_name = argument[1]
                if (!ds_exists(_loot_list, ds_type_list))
                    return false

                var _scan_fn = asset_get_index(""scr_bounty_pouch_saved_list_has_object"")
                for (var _i = 0; _i < ds_list_size(_loot_list); _i++)
                {
                    var _entry = ds_list_find_value(_loot_list, _i)
                    if (!ds_exists(_entry, ds_type_list))
                        continue
                    if (ds_list_find_value(_entry, 0) == _target_name)
                        return true

                    var _entry_data = ds_list_find_value(_entry, 1)
                    if (ds_exists(_entry_data, ds_type_map))
                    {
                        var _nested_list = ds_map_find_value_ext(_entry_data, ""lootList"", -4)
                        if (_scan_fn != -1 && ds_exists(_nested_list, ds_type_list)
                            && script_execute(_scan_fn, _nested_list, _target_name))
                            return true
                    }
                }
                return false
            }
        ", "scr_bounty_pouch_saved_list_has_object");

        Msl.AddFunction(@"
            function scr_bounty_pouch_player_has_object()
            {
                var _target_name = argument[0]
                var _target_object = asset_get_index(_target_name)

                var _scan_fn = asset_get_index(""scr_bounty_pouch_saved_list_has_object"")
                if (_scan_fn == -1)
                    return false

                var _found = false
                with (o_inv_slot)
                {
                    if (_found || !variable_instance_exists(id, ""data"")
                        || !is_numeric(data) || !ds_exists(data, ds_type_map))
                        continue

                    var _belongs_to_player = false
                    var _current_owner = variable_instance_exists(id, ""owner"") ? owner : noone
                    repeat (6)
                    {
                        if (!instance_exists(_current_owner))
                            break
                        if (_current_owner.object_index == o_inventory)
                        {
                            _belongs_to_player = true
                            break
                        }
                        if (!variable_instance_exists(_current_owner, ""owner""))
                            break
                        _current_owner = _current_owner.owner
                    }

                    if (_belongs_to_player)
                    {
                        if (object_index == _target_object)
                        {
                            _found = true
                            continue
                        }
                        var _loot_list = ds_map_find_value_ext(data, ""lootList"", -4)
                        if (ds_exists(_loot_list, ds_type_list)
                            && script_execute(_scan_fn, _loot_list, _target_name))
                            _found = true
                    }
                }
                return _found
            }
        ", "scr_bounty_pouch_player_has_object");

        Msl.AddFunction(@"
            function scr_bounty_pouch_hidden_reward()
            {
                var _item = argument[0]
                if (!instance_exists(_item) || !variable_global_exists(""consum_stat_data"")
                    || !ds_exists(global.consum_stat_data, ds_type_map))
                    return false

                var _custom_key = ""bounty_basket_recipe""
                var _custom_object = asset_get_index(""o_inv_recipe_bounty_basket_recipe"")
                var _custom_learned = false
                var _opened_schematics = scr_atr(""recipesConsumsOpened"")
                if (!__is_undefined(_opened_schematics) && ds_exists(_opened_schematics, ds_type_list))
                    _custom_learned = ds_list_find_index(_opened_schematics, _custom_key) != -1

                var _custom_owned = false
                var _has_object_fn = asset_get_index(""scr_bounty_pouch_player_has_object"")
                if (_has_object_fn != -1)
                    _custom_owned = script_execute(_has_object_fn, ""o_inv_recipe_bounty_basket_recipe"")

                var _reward_object = -1
                var _reward_name = """"
                if (!_custom_learned && !_custom_owned && _custom_object != -1)
                {
                    _reward_object = _custom_object
                    if (global.language == 3)
                        _reward_name = ""随机寻宝背包图纸""
                    else
                        _reward_name = ""Random Treasure Backpack Schematic""
                }
                else
                {
                    if (!variable_global_exists(""bountyPouchFoodRecipePool"")
                        || !is_array(global.bountyPouchFoodRecipePool))
                    {
                        global.bountyPouchFoodRecipePool = []
                        var _consum_keys = ds_map_keys_to_array(global.consum_stat_data)
                        for (var _key_i = 0; _key_i < array_length(_consum_keys); _key_i++)
                        {
                            var _stat_key = _consum_keys[_key_i]
                            var _stat_data = ds_map_find_value(global.consum_stat_data, _stat_key)
                            if (!ds_exists(_stat_data, ds_type_map)
                                || ds_map_find_value_ext(_stat_data, ""Cat"", """") != ""recipe""
                                || string_pos(""recipe_"", _stat_key) != 1)
                                continue

                            var _recipe_key = string_delete(_stat_key, 1, 7)
                            var _recipe_object = asset_get_index(""o_inv_"" + _stat_key)
                            if (_recipe_object != -1)
                                array_push(global.bountyPouchFoodRecipePool, [_recipe_key, _recipe_object])
                        }
                    }

                    var _opened_food = scr_atr(""recipesFoodOpened"")
                    var _unlearned = []
                    for (var _recipe_i = 0; _recipe_i < array_length(global.bountyPouchFoodRecipePool); _recipe_i++)
                    {
                        var _recipe_entry = global.bountyPouchFoodRecipePool[_recipe_i]
                        var _recipe_key = _recipe_entry[0]
                        if (__is_undefined(_opened_food) || !ds_exists(_opened_food, ds_type_list)
                            || ds_list_find_index(_opened_food, _recipe_key) == -1)
                            array_push(_unlearned, _recipe_entry)
                    }

                    if (array_length(_unlearned) > 0)
                    {
                        var _choice = _unlearned[irandom(array_length(_unlearned) - 1)]
                        var _food_key = _choice[0]
                        _reward_object = _choice[1]
                        _reward_name = ds_map_find_value_ext(global.consum_name, _food_key, _food_key)
                        if (global.language == 3)
                            _reward_name = ""菜谱："" + _reward_name
                        else
                            _reward_name = ""Recipe: "" + _reward_name
                    }
                    else
                    {
                        _reward_object = asset_get_index(""o_inv_diamond"")
                        _reward_name = ds_map_find_value_ext(global.consum_name, ""diamond"", global.language == 3 ? ""钻石"" : ""Diamond"")
                    }
                }

                if (_reward_object == -1)
                    return false

                var _reward_added = false
                with (_item)
                    _reward_added = scr_container_add_new_item(_reward_object, 1)
                if (_reward_added)
                {
                    if (_reward_object == _custom_object)
                    {
                        var _contract_fn = asset_get_index(""scr_bounty_revamp_carried_contract"")
                        var _mark_fn = asset_get_index(""scr_bounty_revamp_blueprint_mark_delivered"")
                        if (_contract_fn != -1 && _mark_fn != -1)
                            script_execute(_mark_fn, script_execute(_contract_fn))
                    }
                    if (global.language == 3)
                        scr_actionsLogAddMessage(""~y~随机钱袋：~/~ 获得 ~lg~"" + _reward_name + ""~/~"")
                    else
                        scr_actionsLogAddMessage(""~y~Random Pouch:~/~ obtained ~lg~"" + _reward_name + ""~/~"")
                    return true
                }

                var _notice_fn = asset_get_index(""scr_bounty_revamp_allow_full_notice"")
                if (_notice_fn == -1 || script_execute(_notice_fn, _item))
                {
                    if (global.language == 3)
                        scr_actionsLogAddMessage(""~y~随机钱袋~/~ 已 ~r~装满~/~，未能放入隐藏物品"")
                    else
                        scr_actionsLogAddMessage(""~y~Random Pouch~/~ is ~r~full~/~; the hidden item could not be added"")
                }
                return false
            }
        ", "scr_bounty_pouch_hidden_reward");

        // table_items_stats 的 purse 标记表示“可放进原版钱袋”，宝石和金银小件大多为 true，不能据此排除。
        Msl.AddFunction(@"
            function scr_bounty_pouch_random_reward()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                if (_get_item == -1 || !variable_global_exists(""consum_stat_data""))
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item))
                    return false
                var _reward_id = ds_map_find_value_ext(_item.data, ""idName"", """")
                var _is_basket = _reward_id == ""bounty_basket""
                if (!_is_basket && ds_map_find_value_ext(_item.data, ""bp_level"", 1) < 4)
                    return false
                if (!ds_exists(global.consum_stat_data, ds_type_map))
                    return false
                var _boss_reward = argument_count > 1 && argument[1]
                var _reward_tier = 1
                if (argument_count > 2 && is_real(argument[2]))
                    _reward_tier = max(1, round(argument[2]))

                if (!_is_basket && random(1) < scr_bounty_get_chance(0.01))
                {
                    var _hidden_reward_fn = asset_get_index(""scr_bounty_pouch_hidden_reward"")
                    if (_hidden_reward_fn != -1)
                        return script_execute(_hidden_reward_fn, _item)
                }

                if (!variable_global_exists(""bountyPouchValuablePoolTreasure"")
                    || !is_array(global.bountyPouchValuablePoolTreasure)
                    || !variable_global_exists(""bountyPouchValuablePoolOneCell"")
                    || !is_array(global.bountyPouchValuablePoolOneCell))
                {
                    global.bountyPouchValuablePoolTreasure = []
                    global.bountyPouchValuablePoolOneCell = []
                    var _keys = ds_map_keys_to_array(global.consum_stat_data)
                    var _key_count = array_length(_keys)
                    for (var _key_i = 0; _key_i < _key_count; _key_i++)
                    {
                        var _pool_key = _keys[_key_i]
                        var _pool_data = ds_map_find_value(global.consum_stat_data, _pool_key)
                        if (!ds_exists(_pool_data, ds_type_map))
                            continue
                        if (ds_map_find_value_ext(_pool_data, ""Cat"", """") != ""valuable"")
                            continue
                        if (ds_map_find_value_ext(_pool_data, ""Subcat"", """") == ""quest"")
                            continue

                        var _pool_object = asset_get_index(""o_inv_"" + string(_pool_key))
                        if (_pool_object == -1
                            || _pool_object == asset_get_index(""o_inv_bounty_moneybag"")
                            || _pool_object == asset_get_index(""o_inv_bounty_basket""))
                            continue

                        var _pool_sprite = object_get_sprite(_pool_object)
                        if (_pool_sprite != -1)
                        {
                            var _pool_width = sprite_get_width(_pool_sprite)
                            var _pool_height = sprite_get_height(_pool_sprite)
                            if (_pool_width > 0 && _pool_height > 0
                                && _pool_width <= 81 && _pool_height <= 81)
                                array_push(global.bountyPouchValuablePoolTreasure, _pool_key)
                            if (_pool_width == 27 && _pool_height == 27)
                                array_push(global.bountyPouchValuablePoolOneCell, _pool_key)
                        }
                    }
                }

                var _valuable_keys = _is_basket
                    ? global.bountyPouchValuablePoolTreasure
                    : global.bountyPouchValuablePoolOneCell
                var _reward_pool_count = array_length(_valuable_keys)
                if (_reward_pool_count <= 0)
                    return false

                var _had_add_failure = false
                repeat (30)
                {
                    var _key = _valuable_keys[irandom(_reward_pool_count - 1)]
                    if (_boss_reward)
                    {
                        // Boss 按 Tier 增加抽样次数，并采用基础价格最高的候选。
                        var _sample_count = clamp(3 + (_reward_tier * 2), 5, 12)
                        var _best_price = -1
                        repeat (_sample_count)
                        {
                            var _sample_key = _valuable_keys[irandom(_reward_pool_count - 1)]
                            var _sample_data = ds_map_find_value(global.consum_stat_data, _sample_key)
                            var _sample_price = 0
                            if (ds_exists(_sample_data, ds_type_map))
                                _sample_price = ds_map_find_value_ext(_sample_data, ""Price"", 0)
                            if (!is_real(_sample_price))
                                _sample_price = 0
                            if (_sample_price > _best_price)
                            {
                                _best_price = _sample_price
                                _key = _sample_key
                            }
                        }
                    }
                    var _obj = asset_get_index(""o_inv_"" + string(_key))
                    if (_obj == -1
                        || _obj == asset_get_index(""o_inv_bounty_moneybag"")
                        || _obj == asset_get_index(""o_inv_bounty_basket""))
                        continue

                    var _candidate = scr_inventory_add_item(_obj, _item, -4, true, -4, false)
                    if (!instance_exists(_candidate))
                        continue

                    var _max_reward_cells = _is_basket ? 3 : 1
                    var _valid = variable_instance_exists(_candidate, ""cells_x"")
                        && variable_instance_exists(_candidate, ""cells_y"")
                        && _candidate.cells_x > 0 && _candidate.cells_y > 0
                        && _candidate.cells_x <= _max_reward_cells
                        && _candidate.cells_y <= _max_reward_cells
                    if (_valid && variable_instance_exists(_candidate, ""is_quest"") && _candidate.is_quest)
                        _valid = false

                    var _reward_name = _candidate.name
                    var _amount = 1
                    if (_valid && _is_basket
                        && _obj == asset_get_index(""o_inv_exchange_bill""))
                    {
                        var _bill_tier = clamp(round(_reward_tier), 1, 5)
                        _amount = _boss_reward ? irandom_range(100 * _bill_tier, 300 * _bill_tier)
                            : irandom_range(20 * _bill_tier, 60 * _bill_tier)
                    }
                    else if (_valid && _is_basket
                        && variable_instance_exists(_candidate, ""can_stack"") && _candidate.can_stack)
                        _amount = irandom_range(1, max(1, min(5, _candidate.stack_limit)))
                    instance_destroy(_candidate)

                    if (!_valid)
                        continue

                    var _left = _amount
                    var _is_added = false
                    with (_item)
                    {
                        _is_added = scr_container_add_new_item(_obj, _amount)
                        _left = stack_left
                    }
                    // 新占一个格子时，原版函数会返回 true，但 stack_left 仍保留原数量；
                    // 只有返回 false 时，stack_left 才代表真正未能放入的数量。
                    var _added = _is_added ? _amount : (_amount - _left)
                    if (_added > 0)
                    {
                        if (global.language == 3)
                        {
                            if (_is_basket)
                                scr_actionsLogAddMessage(""~treasure~随机寻宝背包：~/~ +~lg~"" + string(_added) + ""~/~ "" + _reward_name)
                            else
                                scr_actionsLogAddMessage(""~y~随机钱袋：~/~ +~lg~"" + string(_added) + ""~/~ "" + _reward_name)
                        }
                        else
                        {
                            if (_is_basket)
                                scr_actionsLogAddMessage(""~treasure~Random Treasure Backpack:~/~ +~lg~"" + string(_added) + ""~/~ "" + _reward_name)
                            else
                                scr_actionsLogAddMessage(""~y~Random Pouch:~/~ +~lg~"" + string(_added) + ""~/~ "" + _reward_name)
                        }
                        return true
                    }

                    _had_add_failure = true
                }

                var _notice_fn = asset_get_index(""scr_bounty_revamp_allow_full_notice"")
                if (_had_add_failure && (_notice_fn == -1 || script_execute(_notice_fn, _item)))
                {
                    if (global.language == 3)
                    {
                        if (_is_basket)
                            scr_actionsLogAddMessage(""~treasure~随机寻宝背包~/~ 已 ~r~装满~/~"")
                        else
                            scr_actionsLogAddMessage(""~y~随机钱袋~/~ 已 ~r~装满~/~"")
                    }
                    else
                    {
                        if (_is_basket)
                            scr_actionsLogAddMessage(""~treasure~Random Treasure Backpack~/~ is ~r~full~/~"")
                        else
                            scr_actionsLogAddMessage(""~y~Random Pouch~/~ is ~r~full~/~"")
                    }
                }
                return false
            }
        ", "scr_bounty_pouch_random_reward");

        Msl.AddFunction(@"
            function scr_bounty_pouch_get_upgrade_requirement_text()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                var _ensure = asset_get_index(""scr_bounty_pouch_item_ensure"")
                if (_get_item == -1 || _ensure == -1)
                    return """"
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item) || !script_execute(_ensure, _item))
                    return """"
                var _progress = asset_get_index(""scr_bounty_revamp_upgrade_progress"")
                return _progress == -1 ? """" : script_execute(_progress, _item)
            }
        ", "scr_bounty_pouch_get_upgrade_requirement_text");

        Msl.AddFunction(@"
            function scr_bounty_pouch_can_upgrade()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                var _show = asset_get_index(""scr_bounty_pouch_should_show_upgrade"")
                var _ensure = asset_get_index(""scr_bounty_pouch_item_ensure"")
                if (_get_item == -1 || _show == -1 || _ensure == -1)
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item) || !script_execute(_show, _item) || !script_execute(_ensure, _item))
                    return false
                if (!variable_instance_exists(_item, ""owner"") || !instance_exists(_item.owner))
                    return false
                if (_item.owner.object_index == o_trade_inventory)
                    return false
                if (!ds_map_find_value_ext(_item.data, ""bp_upgrade_ready"", false))
                    return false

                var _amount_fn = asset_get_index(""scr_bounty_pouch_get_content_amount"")
                var _currency_fn = asset_get_index(""scr_bounty_pouch_has_only_required_currency"")
                var _confirmed_amount = ds_map_find_value_ext(_item.data, ""bp_full_amount"", 0)
                var _current_amount = _amount_fn == -1 ? 0 : script_execute(_amount_fn, _item)
                var _currency_valid = _currency_fn != -1 && script_execute(_currency_fn, _item)
                if (!_currency_valid || _confirmed_amount <= 0 || _current_amount < _confirmed_amount)
                {
                    ds_map_replace(_item.data, ""bp_upgrade_ready"", false)
                    ds_map_replace(_item.data, ""bp_full_amount"", 0)
                    script_execute(_ensure, _item)
                    return false
                }
                return true
            }
        ", "scr_bounty_pouch_can_upgrade");

        Msl.AddFunction(@"
            function scr_bounty_pouch_mark_full()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                var _ensure = asset_get_index(""scr_bounty_pouch_item_ensure"")
                var _amount_fn = asset_get_index(""scr_bounty_pouch_get_content_amount"")
                var _currency_fn = asset_get_index(""scr_bounty_pouch_has_only_required_currency"")
                if (_get_item == -1 || _ensure == -1 || _amount_fn == -1 || _currency_fn == -1)
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item) || !script_execute(_ensure, _item))
                    return false
                if (argument_count < 2 || !argument[1])
                    return false
                var _level = ds_map_find_value_ext(_item.data, ""bp_level"", 1)
                if (_level >= 4
                    || ds_map_find_value_ext(_item.data, ""bp_upgrade_ready"", false))
                    return false
                if (!script_execute(_currency_fn, _item))
                    return false

                var _full_amount = script_execute(_amount_fn, _item)
                if (_full_amount <= 0)
                    return false
                ds_map_replace(_item.data, ""bp_upgrade_ready"", true)
                ds_map_replace(_item.data, ""bp_full_amount"", _full_amount)
                script_execute(_ensure, _item)
                if (global.language == 3)
                    scr_actionsLogAddMessage(""~y~"" + _item.name + ""~/~ 已装满，可右键升级"")
                else
                    scr_actionsLogAddMessage(""~y~"" + _item.name + ""~/~ is full and can now be upgraded"")
                return true
            }
        ", "scr_bounty_pouch_mark_full");

        Msl.AddFunction(@"
            function scr_bounty_pouch_upgrade()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                var _ensure = asset_get_index(""scr_bounty_pouch_item_ensure"")
                var _can_upgrade = asset_get_index(""scr_bounty_pouch_can_upgrade"")
                if (_get_item == -1 || _ensure == -1 || _can_upgrade == -1)
                    return false
                var _item = script_execute(_get_item, argument[0])
                if (!instance_exists(_item) || !script_execute(_can_upgrade, _item))
                    return false

                var _new_level = min(4, ds_map_find_value_ext(_item.data, ""bp_level"", 1) + 1)
                var _clear_fn = asset_get_index(""scr_bounty_pouch_clear_contents"")
                if (_clear_fn != -1)
                    script_execute(_clear_fn, _item)
                ds_map_replace(_item.data, ""bp_level"", _new_level)
                ds_map_replace(_item.data, ""bp_upgraded"", _new_level >= 2)
                ds_map_replace(_item.data, ""bp_upgrade_ready"", false)
                ds_map_replace(_item.data, ""bp_full_amount"", 0)
                ds_map_replace(_item.data, ""bp_cleared_level"", _new_level)
                script_execute(_ensure, _item)
                audio_play_sound(snd_level_up, 6, 0)
                if (global.language == 3)
                {
                    if (_new_level == 2)
                        scr_actionsLogAddMessage(""升级为 ~y~爆金钱袋~/~，之后生成 ~lg~更多赏金~/~"")
                    else if (_new_level == 3)
                        scr_actionsLogAddMessage(""升级为 ~y~古币钱袋~/~：击杀敌人可获得金币与古代钱币奖励"")
                    else
                        scr_actionsLogAddMessage(""升级为 ~y~随机钱袋~/~：击杀敌人可获得金币与贵重物品奖励"")
                }
                else
                {
                    if (_new_level == 2)
                        scr_actionsLogAddMessage(""Upgraded to ~y~Goldburst Pouch~/~: future kills now generate ~lg~more bounty~/~"")
                    else if (_new_level == 3)
                        scr_actionsLogAddMessage(""Upgraded to ~y~Ancient Coin Pouch~/~: kills may grant crowns and Ancient Coins"")
                    else
                        scr_actionsLogAddMessage(""Upgraded to ~y~Random Pouch~/~: kills may grant crowns and valuables"")
                }
                return true
            }
        ", "scr_bounty_pouch_upgrade");
    }

    // 3) scr_inventory_get_cell_param 按 object_index 写死容器网格。前三个等级使用
    //    钱币类型，随机钱袋则切换为通用物品类型；四级若仍返回钱币类型，任何随机
    //    物品都会被 scr_inv_container_add 拒绝并被误报为“已装满”。
    private static void AddBountyShopFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_shop_get_rank()
            {
                var _points = clamp(argument[0], 0, 10000)
                if (_points >= 10000) return 7
                if (_points >= 8500) return 6
                if (_points >= 7000) return 5
                if (_points >= 5000) return 4
                if (_points >= 3000) return 3
                if (_points >= 1500) return 2
                if (_points >= 500) return 1
                return 0
            }
        ", "scr_bounty_shop_get_rank");

        Msl.AddFunction(@"
            function scr_bounty_basket_get_drop_chance()
            {
                var _shop_obj = asset_get_index(""o_inv_bounty_shop_contract"")
                var _ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                var _points = 0
                if (_shop_obj != -1 && _ensure != -1)
                {
                    with (o_inv_slot)
                    {
                        if (object_index == _shop_obj
                            && variable_instance_exists(id, ""owner"") && instance_exists(owner)
                            && owner.object_index == o_inventory
                            && variable_instance_exists(id, ""slotDestroyed"") && !slotDestroyed
                            && script_execute(_ensure, id))
                        {
                            _points = ds_map_find_value_ext(data, ""bounty_shop_points"", 0)
                            break
                        }
                    }
                }
                return scr_bounty_get_chance(0.06 + (clamp(_points, 0, 10000) / 10000) * 0.36)
            }
        ", "scr_bounty_basket_get_drop_chance");

        Msl.AddFunction(@"
            function scr_bounty_shop_runtime_init()
            {
                var _item = argument[0]
                if (!instance_exists(_item))
                    return false

                var _zero_fields = [
                    ""Food_BP"", ""Beverage_BP"", ""Alcohol_BP"", ""Medicine_BP"", ""Jewelry_BP"",
                    ""Valuable_BP"", ""Drug_BP"", ""Scroll_BP"", ""Junk_BP"", ""Ingredient_BP"",
                    ""Commodity_BP"", ""Curse_BP"", ""Treasure_BP"", ""Treatise_BP"", ""Weapon_BP"",
                    ""Armor_BP"", ""Book_BP"", ""Material_BP"", ""Tool_BP"", ""Bag_BP"",
                    ""Backpack_BP"", ""Additive_BP"", ""Ammo_BP"", ""Herb_BP"", ""Recipe_BP"",
                    ""Schematic_BP"", ""Wheat_BP"", ""Coal_BP"", ""Salt_BP"", ""Timber_BP"",
                    ""Ale_BP"", ""Wine_BP"", ""Cider_BP"", ""Gold_BP"", ""Silver_BP"",
                    ""Metal_BP"", ""Leather_BP"", ""Cloth_BP"", ""Wood_BP"", ""Gem_BP"",
                    ""Food_BP_Mod"", ""Beverage_BP_Mod"", ""Alcohol_BP_Mod"", ""Medicine_BP_Mod"",
                    ""Weapon_BP_Mod"", ""Armor_BP_Mod"", ""Jewelry_BP_Mod"", ""Valuable_BP_Mod"",
                    ""Drug_BP_Mod"", ""Ingredient_BP_Mod"", ""Commodity_BP_Mod"", ""Material_BP_Mod"",
                    ""Herb_BP_Mod"", ""Tool_BP_Mod"", ""Gold_BP_Mod"", ""Silver_BP_Mod"",
                    ""Metal_BP_Mod"", ""Leather_BP_Mod"", ""Cloth_BP_Mod"", ""Wood_BP_Mod"",
                    ""Gem_BP_Mod"", ""Wheat_BP_Mod"", ""Coal_BP_Mod"", ""Salt_BP_Mod"",
                    ""Timber_BP_Mod"", ""Ale_BP_Mod"", ""Wine_BP_Mod"", ""Cider_BP_Mod"",
                    ""Food_SP_Mod"", ""Beverage_SP_Mod"", ""Alcohol_SP_Mod"", ""Medicine_SP_Mod"",
                    ""Weapon_SP_Mod"", ""Armor_SP_Mod"", ""Jewelry_SP_Mod"", ""Valuable_SP_Mod"",
                    ""Drug_SP_Mod"", ""Ingredient_SP_Mod"", ""Treatise_SP_Mod"", ""Commodity_SP_Mod"",
                    ""Material_SP_Mod"", ""Tool_SP_Mod"", ""Ammo_SP_Mod"", ""Gold_SP_Mod"",
                    ""Silver_SP_Mod"", ""Metal_SP_Mod"", ""Leather_SP_Mod"", ""Cloth_SP_Mod"",
                    ""Wood_SP_Mod"", ""Gem_SP_Mod"", ""Wheat_SP_Mod"", ""Coal_SP_Mod"",
                    ""Salt_SP_Mod"", ""Timber_SP_Mod"", ""Ale_SP_Mod"", ""Wine_SP_Mod"",
                    ""Cider_SP_Mod"", ""Armor_Supply"", ""Weapon_Supply"", ""Food_Supply"",
                    ""Medicine_Supply"", ""Alcohol_Supply"", ""Tool_Supply"", ""Commodity_Supply"",
                    ""Wheat_Supply"", ""Salt_Supply"", ""Timber_Supply"", ""Coal_Supply"",
                    ""Ale_Supply"", ""Wine_Supply"", ""Cider_Supply"", ""Armor_Demand"",
                    ""Weapon_Demand"", ""Food_Demand"", ""Medicine_Demand"", ""Alcohol_Demand"",
                    ""Tool_Demand"", ""Commodity_Demand"", ""Wheat_Demand"", ""Salt_Demand"",
                    ""Timber_Demand"", ""Coal_Demand"", ""Ale_Demand"", ""Wine_Demand"",
                    ""Cider_Demand""
                ]
                for (var _i = 0; _i < array_length(_zero_fields); _i++)
                    variable_instance_set(_item, _zero_fields[_i], 0)

                var _list_fields = [
                    ""buying_loot_category"", ""buying_loot_object"", ""buying_loot_material"",
                    ""buying_material_list"", ""item_bp_mod_list"", ""item_sp_mod_list"",
                    ""singular_stock_list""
                ]
                for (var _i = 0; _i < array_length(_list_fields); _i++)
                {
                    var _field = _list_fields[_i]
                    if (!variable_instance_exists(_item, _field)
                        || !ds_exists(variable_instance_get(_item, _field), ds_type_list))
                        variable_instance_set(_item, _field, __dsDebuggerListCreate())
                }

                var _occupation_key = ""bounty_shop_remote""
                if (variable_global_exists(""npc_info"") && ds_exists(global.npc_info, ds_type_map))
                {
                    if (global.language == 3)
                        ds_map_set(global.npc_info, _occupation_key, ""远程赏金商会"")
                    else
                        ds_map_set(global.npc_info, _occupation_key, ""Remote Bounty Guild"")
                }

                with (_item)
                {
                    if (ds_list_empty(buying_loot_category))
                    {
                        scr_buying_loot_category(
                            ""weapon"", ""armor"", ""jewelry"", ""medicine"", ""food"", ""beverage"",
                            ""alcohol"", ""drug"", ""tool"", ""ammo"", ""valuable"", ""ingredient"",
                            ""material"", ""commodity"", ""book"", ""treatise"", ""scroll"", ""herb"")
                    }
                    Trade_Hovers = true
                    can_repair = false
                    is_dialog = false
                    avatar = asset_get_index(""s_bounty_shop_avatar"")
                    occupation = _occupation_key
                    show_town = false
                    show_faction = false
                    faction_key = ""BountyGuild""
                    Stolen_Goods = true
                    is_buys_curse_item = false
                    Buying_Tags = """"
                    Buying_Quality = """"
                    Buying_Tier = 0
                    Durability_Threshold = 0
                    Material_Spec = [""all""]
                    Price_Fluctuations = false
                    BP_Fluctuation = 0
                    SP_Fluctuation = 0
                    BP_Mod = 1
                    SP_Mod = 1
                    Trade_Favorability = 0
                    is_weapon_in_stock = true
                    Equipment_Tier_Min = 1
                    Equipment_Tier_Max = 5
                    Restock_Time = 72
                    Global_Restock = false
                    Repair_Prices = 1
                    town = ""Osbrook""
                    location_town = ""Osbrook""
                    village_xy = [0, 0]
                    gold = ds_map_find_value_ext(data, ""bounty_shop_gold"", 12000)
                }
                return true
            }
        ", "scr_bounty_shop_runtime_init");

        Msl.AddFunction(@"
            function scr_bounty_shop_item_ensure()
            {
                var _item = argument[0]
                var _show_collection = argument_count > 1 && argument[1]
                if (!instance_exists(_item) || !variable_instance_exists(_item, ""data"")
                    || !is_numeric(_item.data) || !ds_exists(_item.data, ds_type_map))
                    return false
                if (ds_map_find_value_ext(_item.data, ""idName"", """") != ""bounty_shop_contract"")
                    return false

                var _old_schema = ds_map_find_value_ext(_item.data, ""bounty_shop_schema_version"", 0)
                if (_old_schema < 2 && ds_map_exists(_item.data, ""bounty_shop_points""))
                {
                    var _legacy_points = max(0, ds_map_find_value_ext(_item.data, ""bounty_shop_points"", 0))
                    var _migrated_points = 0
                    if (_legacy_points <= 30)
                        _migrated_points = _legacy_points * 10
                    else if (_legacy_points <= 90)
                        _migrated_points = 300 + ((_legacy_points - 30) * 10)
                    else if (_legacy_points <= 200)
                        _migrated_points = 900 + ((_legacy_points - 90) * (900 / 110))
                    else
                        _migrated_points = 1800 + ((min(_legacy_points, 400) - 200) * 6)
                    ds_map_set(_item.data, ""bounty_shop_points"", clamp(_migrated_points, 0, 3000))
                }
                if (_old_schema < 3 && ds_map_exists(_item.data, ""bounty_shop_points""))
                {
                    var _previous_points = clamp(ds_map_find_value_ext(_item.data, ""bounty_shop_points"", 0), 0, 3000)
                    var _expanded_points = 0
                    if (_previous_points <= 300)
                        _expanded_points = _previous_points * 5
                    else if (_previous_points <= 900)
                        _expanded_points = 1500 + ((_previous_points - 300) * 2.5)
                    else if (_previous_points <= 1800)
                        _expanded_points = 3000 + ((_previous_points - 900) * (4000 / 900))
                    else
                        _expanded_points = 7000 + ((_previous_points - 1800) * (1500 / 1200))
                    ds_map_set(_item.data, ""bounty_shop_points"", clamp(_expanded_points, 0, 8500))
                }
                ds_map_set(_item.data, ""bounty_shop_schema_version"", 3)
                if (!ds_map_exists(_item.data, ""bounty_shop_points""))
                    ds_map_add(_item.data, ""bounty_shop_points"", 0)
                if (ds_map_exists(_item.data, ""bounty_shop_refresh_points""))
                    ds_map_delete(_item.data, ""bounty_shop_refresh_points"")
                if (!ds_map_exists(_item.data, ""bounty_shop_restock_timestamp""))
                    ds_map_add(_item.data, ""bounty_shop_restock_timestamp"", scr_timeGetTimestamp())
                if (!ds_map_exists(_item.data, ""bounty_shop_stock_ready""))
                    ds_map_add(_item.data, ""bounty_shop_stock_ready"", false)
                if (!ds_map_exists(_item.data, ""bounty_shop_first_stock_generated""))
                    ds_map_add(_item.data, ""bounty_shop_first_stock_generated"",
                        ds_map_find_value_ext(_item.data, ""bounty_shop_stock_ready"", false))
                if (!ds_map_exists(_item.data, ""bounty_shop_gold""))
                    ds_map_add(_item.data, ""bounty_shop_gold"", 12000)
                if (!ds_map_exists(_item.data, ""bounty_shop_summon_window""))
                    ds_map_add(_item.data, ""bounty_shop_summon_window"", -1)
                if (!ds_map_exists(_item.data, ""bounty_shop_summon_warn_window""))
                    ds_map_add(_item.data, ""bounty_shop_summon_warn_window"", -1)

                var _stock = ds_map_find_value_ext(_item.data, ""bounty_shop_stock"", -4)
                if (!ds_exists(_stock, ds_type_list))
                {
                    if (ds_map_exists(_item.data, ""bounty_shop_stock""))
                        ds_map_delete(_item.data, ""bounty_shop_stock"")
                    ds_map_add_list(_item.data, ""bounty_shop_stock"", __dsDebuggerListCreate())
                }

                var _runtime = asset_get_index(""scr_bounty_shop_runtime_init"")
                if (_runtime != -1)
                    script_execute(_runtime, _item)

                var _points = clamp(ds_map_find_value_ext(_item.data, ""bounty_shop_points"", 0), 0, 10000)
                ds_map_set(_item.data, ""bounty_shop_points"", _points)
                var _rank_fn = asset_get_index(""scr_bounty_shop_get_rank"")
                var _rank = _rank_fn == -1 ? 0 : script_execute(_rank_fn, _points)

                var _buy = [1.80, 1.70, 1.60, 1.48, 1.38, 1.28, 1.18, 1.10]
                var _sell = [0.08, 0.09, 0.10, 0.12, 0.14, 0.16, 0.19, 0.22]
                var _restock_hours = [72, 60, 54, 48, 42, 36, 30, 24]
                var _pouch_level = 1
                var _pouch_level_fn = asset_get_index(""scr_bounty_shop_get_pouch_level"")
                if (_pouch_level_fn != -1)
                    _pouch_level = script_execute(_pouch_level_fn)
                var _tier_min = [2, 3, 4, 5]
                var _tier_max = [3, 4, 5, 5]
                var _rank_cn = [""陌生"", ""初识"", ""熟悉"", ""认可"", ""友好"", ""尊敬"", ""崇敬"", ""传奇""]
                var _rank_en = [""Unknown"", ""Acquainted"", ""Familiar"", ""Recognized"",
                    ""Friendly"", ""Respected"", ""Revered"", ""Legendary""]
                var _buying_rate_fields = [
                    ""Food_BP"", ""Beverage_BP"", ""Alcohol_BP"", ""Medicine_BP"", ""Jewelry_BP"",
                    ""Valuable_BP"", ""Drug_BP"", ""Scroll_BP"", ""Junk_BP"", ""Ingredient_BP"",
                    ""Commodity_BP"", ""Curse_BP"", ""Treasure_BP"", ""Treatise_BP"", ""Weapon_BP"",
                    ""Armor_BP"", ""Book_BP"", ""Material_BP"", ""Tool_BP"", ""Bag_BP"",
                    ""Backpack_BP"", ""Additive_BP"", ""Ammo_BP"", ""Herb_BP"", ""Recipe_BP"",
                    ""Schematic_BP""
                ]
                var _contract_loot_object = asset_get_index(""o_loot_bounty_shop_contract"")
                with (_item)
                {
                    idName = ""bounty_shop_contract""
                    ds_map_set(data, ""idName"", idName)
                    base_price = 0
                    price = 0
                    can_stack = false
                    charge = 0
                    delete_after_use = false
                    can_equip = false
                    additional_category = ""BountyShop""
                    if (object_index == _contract_loot_object)
                    {
                        sprite_index = asset_get_index(""s_loot_bounty_shop_contract"")
                        image_index = 0
                    }
                    else
                    {
                        s_index = asset_get_index(""s_inv_bounty_shop_contract"")
                        i_index = 0
                    }
                    image_speed = 0
                    bounty_shop_buy_multiplier = _buy[_rank]
                    bounty_shop_sell_multiplier = _sell[_rank]
                    Restock_Time = _restock_hours[_rank]
                    SP_Mod = bounty_shop_buy_multiplier
                    BP_Mod = 1
                    for (var _i = 0; _i < array_length(_buying_rate_fields); _i++)
                        variable_instance_set(id, _buying_rate_fields[_i], bounty_shop_sell_multiplier)
                    Equipment_Tier_Min = _tier_min[_pouch_level - 1]
                    Equipment_Tier_Max = _tier_max[_pouch_level - 1]
                    gold = ds_map_find_value_ext(data, ""bounty_shop_gold"", 12000)
                    if (global.language == 3)
                    {
                        name = ""赏金商会契约""
                        mid_text = ""~y~商会声望~/~："" + _rank_cn[_rank] + chr(10)
                            + ""~y~赏金点数~/~："" + string(floor(_points)) + ""/10000"" + chr(10)
                            + ""~r~契约仅此一份，丢失无法补发。~/~""
                        desc = ""右键打开赏金商店或选择商会委托。声望提升商品品质、库存与补货速度。""
                    }
                    else
                    {
                        name = ""Bounty Guild Contract""
                        mid_text = ""~y~Guild Standing~/~: "" + _rank_en[_rank] + chr(10)
                            + ""~y~Bounty Points~/~: "" + string(floor(_points)) + ""/10000"" + chr(10)
                            + ""~r~This contract is unique and cannot be replaced if lost.~/~""
                        desc = ""Right-click for the bounty shop or guild commissions. Standing improves quality, stock and restocks.""
                    }
                    var _detail_fns = [""scr_bounty_revamp_contract_progress"",
                        ""scr_bounty_revamp_commission_summary"", ""scr_bounty_revamp_blueprint_summary""]
                    for (var _detail_i = 0; _detail_i < array_length(_detail_fns); _detail_i++)
                    {
                        var _detail_fn = asset_get_index(_detail_fns[_detail_i])
                        if (_detail_fn != -1)
                        {
                            var _detail = script_execute(_detail_fn, id)
                            if (_detail != """")
                                mid_text += chr(10) + _detail
                        }
                    }
                    if (_show_collection)
                    {
                        var _collection_fn = asset_get_index(""scr_bounty_revamp_collection_text"")
                        if (_collection_fn != -1)
                        {
                            var _collection_text = script_execute(_collection_fn)
                            if (_collection_text != """")
                                mid_text += chr(10) + _collection_text
                        }
                    }
                    ds_map_set(data, ""Name"", name)
                    ds_map_set(data, ""Colour"", make_colour_rgb(229, 193, 85))
                    ds_map_set(data, ""charge"", 0)
                }
                return true
            }
        ", "scr_bounty_shop_item_ensure");

        Msl.AddFunction(@"
            function scr_bounty_shop_get_pouch_level()
            {
                var _pouch_obj = asset_get_index(""o_inv_bounty_moneybag"")
                var _level = 1
                with (o_inv_slot)
                {
                    if (object_index == _pouch_obj && instance_exists(owner)
                        && owner.object_index == o_inventory && !slotDestroyed)
                        _level = max(_level, ds_map_find_value_ext(data, ""bp_level"", 1))
                }
                return clamp(round(_level), 1, 4)
            }
        ", "scr_bounty_shop_get_pouch_level");

        Msl.AddFunction(@"
            function scr_bounty_shop_roll_tier()
            {
                var _level = clamp(round(argument[0]), 1, 4)
                var _rank = argument_count > 1 ? clamp(round(argument[1]), 0, 7) : 0
                var _base_tier = min(_level + 1, 5)
                var _roll = random(1)
                var _upgrade_chance = scr_bounty_get_chance(min(10 + (_rank * 8), 66) / 100)
                var _second_upgrade_chance = scr_bounty_get_chance(max(0, (_rank - 3) * 4) / 100)
                var _tier = _base_tier
                if (_roll < _second_upgrade_chance)
                    _tier += 2
                else if (_roll < _upgrade_chance)
                    _tier += 1
                return clamp(_tier, _base_tier, 5)
            }
        ", "scr_bounty_shop_roll_tier");

        Msl.AddFunction(@"
            function scr_bounty_equipment_ensure()
            {
                var _item = argument[0]
                if (!instance_exists(_item) || !variable_instance_exists(_item, ""data"")
                    || !is_numeric(_item.data) || !ds_exists(_item.data, ds_type_map))
                    return false

                var _is_new = argument_count > 1
                var _marked = ds_map_find_value_ext(_item.data, ""bounty_equipment"", false)
                if (!_marked && !_is_new)
                    return false

                var _tier = _is_new ? clamp(round(argument[1]), 3, 5)
                    : clamp(round(ds_map_find_value_ext(_item.data, ""bounty_equipment_tier"", 3)), 3, 5)
                var _bonus = (_tier - 1) * 0.125
                var _base_price = ds_map_find_value_ext(_item.data, ""bounty_equipment_base_price"", -1)
                if (_base_price < 0)
                {
                    _base_price = max(1, _item.base_price)
                    ds_map_set(_item.data, ""bounty_equipment_base_price"", _base_price)
                }
                var _bounty_price = max(1, math_round(_base_price * 1.2))
                var _base_name = ds_map_find_value_ext(_item.data, ""bounty_equipment_base_name"", """")
                if (_base_name == """")
                    _base_name = ds_map_find_value_ext(_item.data, ""Name"", """")
                if (_base_name == """")
                    _base_name = variable_instance_get_ext(_item, ""name"", """")
                if (_base_name == """")
                    _base_name = ds_map_find_value_ext(_item.data, ""idName"", ""Bounty Equipment"")
                if (string_pos(""赏金 "", _base_name) == 1)
                    _base_name = string_delete(_base_name, 1, 3)
                if (string_pos(""Bounty "", _base_name) == 1)
                    _base_name = string_delete(_base_name, 1, 7)
                var _display_name = (global.language == 3 ? ""赏金 "" : ""Bounty "") + _base_name

                ds_map_set(_item.data, ""bounty_equipment"", true)
                ds_map_set(_item.data, ""bounty_equipment_tier"", _tier)
                ds_map_set(_item.data, ""bounty_equipment_bonus"", _bonus)
                ds_map_set(_item.data, ""bounty_equipment_base_name"", _base_name)
                ds_map_set(_item.data, ""Colour"", make_colour_rgb(229, 193, 85))
                ds_map_set(_item.data, ""identified"", true)
                for (var _i = 0; _i < 10; _i++)
                {
                    var _char_key = ""Char"" + string(_i)
                    if (ds_map_exists(_item.data, _char_key))
                        ds_map_delete(_item.data, _char_key)
                }

                with (_item)
                {
                    base_price = _bounty_price
                    price = base_price
                    name = _display_name
                    ds_map_set(data, ""Name"", _display_name)
                    additional_category = ""BountyEquipment""
                    if (global.language == 3)
                        mid_text = ""~y~赏金点数获取~/~ +"" + string(_bonus * 100) + ""%"" + chr(10)
                            + ""不可附魔，不可出售；多件装备只取最高加成。""
                    else
                        mid_text = ""~y~Bounty point gain~/~ +"" + string(_bonus * 100) + ""%"" + chr(10)
                            + ""Cannot be enchanted or sold; only the highest bonus applies.""
                }
                return true
            }
        ", "scr_bounty_equipment_ensure");

        Msl.AddFunction(@"
            function scr_bounty_shop_generate_stock()
            {
                var _contract = argument[0]
                var _trade = argument[1]
                if (!instance_exists(_contract) || !instance_exists(_trade))
                    return false

                var _pouch_level_fn = asset_get_index(""scr_bounty_shop_get_pouch_level"")
                var _roll_tier_fn = asset_get_index(""scr_bounty_shop_roll_tier"")
                var _bounty_ensure_fn = asset_get_index(""scr_bounty_equipment_ensure"")
                var _rank_fn = asset_get_index(""scr_bounty_shop_get_rank"")
                var _cache_ensure_fn = asset_get_index(""scr_bounty_cache_item_ensure"")
                var _cache_obj = asset_get_index(""o_inv_bounty_cache"")
                var _pouch_ensure_fn = asset_get_index(""scr_bounty_pouch_item_ensure"")
                var _pouch_clear_fn = asset_get_index(""scr_bounty_pouch_clear_contents"")
                var _pouch_obj = asset_get_index(""o_inv_bounty_moneybag"")
                if (_pouch_level_fn == -1 || _roll_tier_fn == -1
                    || _bounty_ensure_fn == -1 || _rank_fn == -1
                    || _cache_ensure_fn == -1 || _cache_obj == -1
                    || _pouch_ensure_fn == -1 || _pouch_obj == -1)
                    return false
                var _pouch_level = script_execute(_pouch_level_fn)
                var _points = ds_map_find_value_ext(_contract.data, ""bounty_shop_points"", 0)
                var _rank = script_execute(_rank_fn, _points)
                __dsDebuggerListClear(global.item_buffer)

                // Every fresh stock contains exactly one random pouch. It starts empty and its
                // listed price depends only on its level, not on standing or later transactions.
                var _shop_pouch = noone
                with (_trade)
                    _shop_pouch = scr_inventory_add_item(_pouch_obj)
                if (instance_exists(_shop_pouch))
                {
                    var _shop_pouch_level = irandom_range(1, 4)
                    ds_map_set(_shop_pouch.data, ""bp_level"", _shop_pouch_level)
                    ds_map_set(_shop_pouch.data, ""bp_upgraded"", _shop_pouch_level >= 2)
                    ds_map_set(_shop_pouch.data, ""bp_upgrade_ready"", false)
                    ds_map_set(_shop_pouch.data, ""bp_full_amount"", 0)
                    ds_map_set(_shop_pouch.data, ""bp_cleared_level"", _shop_pouch_level)
                    if (_pouch_clear_fn != -1)
                        script_execute(_pouch_clear_fn, _shop_pouch)
                    script_execute(_pouch_ensure_fn, _shop_pouch)
                }

                if (!ds_map_find_value_ext(_contract.data, ""bounty_shop_first_stock_generated"", false))
                {
                    var _first_tier = max(3, script_execute(_roll_tier_fn, _pouch_level, _rank))
                    var _first_weapon = scr_find_weapon_params(
                        _first_tier, _first_tier, ""all"", ""all"",
                        ""aldor common uncommon rare brynn aldwynn maen elven nistra fjall skadia magic"",
                        true, ""all"", true)
                    var _first_bounty_item = noone
                    if (!__is_undefined(_first_weapon) && _first_weapon != -4)
                    {
                        with (_trade)
                            _first_bounty_item = scr_inventory_add_weapon(_first_weapon, 1, true, true, true, true)
                    }
                    var _first_stock_complete = instance_exists(_first_bounty_item)
                    if (instance_exists(_first_bounty_item))
                        _first_stock_complete = script_execute(_bounty_ensure_fn, _first_bounty_item, _first_tier)

                    for (var _first_cache_level = 1; _first_cache_level <= 6; _first_cache_level++)
                    {
                        var _first_cache_item = noone
                        with (_trade)
                            _first_cache_item = scr_inventory_add_item(_cache_obj)
                        if (instance_exists(_first_cache_item))
                        {
                            if (!script_execute(_cache_ensure_fn, _first_cache_item, _first_cache_level))
                                _first_stock_complete = false
                        }
                        else
                            _first_stock_complete = false
                    }
                    if (_first_stock_complete)
                        ds_map_set(_contract.data, ""bounty_shop_first_stock_generated"", true)
                }

                var _equipment_min = [8, 9, 10, 12, 13, 14, 16, 18]
                var _equipment_max = [10, 11, 12, 15, 16, 17, 20, 22]
                var _consum_min = [6, 6, 7, 8, 9, 9, 10, 12]
                var _consum_max = [8, 9, 9, 10, 11, 12, 14, 16]
                var _rare_chance = [3, 4, 5, 7, 8, 9, 11, 13]
                var _uncommon_chance = [15, 18, 20, 25, 28, 30, 35, 40]
                var _equipment_count = irandom_range(_equipment_min[_rank], _equipment_max[_rank])
                repeat (_equipment_count)
                {
                    var _tier = script_execute(_roll_tier_fn, _pouch_level, _rank)
                    var _make_bounty = random(1) < scr_bounty_get_chance(clamp(_points / 10000, 0, 1) * 0.35)
                    if (_make_bounty)
                        _tier = max(3, _tier)
                    var _weapon = scr_find_weapon_params(
                        _tier, _tier, ""all"", ""all"",
                        ""aldor common uncommon rare brynn aldwynn maen elven nistra fjall skadia magic"",
                        true, ""all"", true)
                    if (!__is_undefined(_weapon) && _weapon != -4)
                    {
                        var _quality = 1
                        if (!_make_bounty)
                        {
                            var _quality_roll = random(1)
                            if (_quality_roll < scr_bounty_get_chance(_rare_chance[_rank] / 100))
                                _quality = 3
                            else if (_quality_roll < scr_bounty_get_chance(_uncommon_chance[_rank] / 100))
                                _quality = 2
                        }
                        var _generated = noone
                        with (_trade)
                            _generated = scr_inventory_add_weapon(_weapon, _quality, true, true, true, true)
                        if (_make_bounty && instance_exists(_generated))
                            script_execute(_bounty_ensure_fn, _generated, _tier)
                    }
                }

                var _categories = [""medicine"", ""food"", ""drug"", ""tool""]
                var _consum_count = irandom_range(_consum_min[_rank], _consum_max[_rank])
                repeat (_consum_count)
                {
                    var _category = _categories[irandom(array_length(_categories) - 1)]
                    with (_trade)
                        scr_inventory_add_consum_category(_category, ""aldor common uncommon"", true)
                }

                var _cache_roll_fn = asset_get_index(""scr_bounty_cache_roll_level"")
                var _cache_count_min = [6, 6, 7, 8, 8, 9, 10, 11]
                var _cache_count_max = [11, 11, 12, 13, 13, 14, 15, 16]
                if (_cache_roll_fn != -1 && _cache_ensure_fn != -1 && _cache_obj != -1)
                {
                    var _cache_count = irandom_range(_cache_count_min[_rank], _cache_count_max[_rank])
                    repeat (_cache_count)
                    {
                        var _cache_level = script_execute(_cache_roll_fn, _rank)
                        var _cache_item = noone
                        with (_trade)
                            _cache_item = scr_inventory_add_item(_cache_obj)
                        if (instance_exists(_cache_item))
                            script_execute(_cache_ensure_fn, _cache_item, _cache_level)
                    }
                }

                var _stock_min = [20, 24, 28, 32, 36, 40, 44, 48]
                var _count_fn = asset_get_index(""scr_bounty_shop_count_stock"")
                var _stock_count = _count_fn == -1 ? _stock_min[_rank]
                    : script_execute(_count_fn, _trade)
                var _fill_attempts = 0
                while (_stock_count < _stock_min[_rank] && _fill_attempts < 80)
                {
                    var _category = _categories[irandom(array_length(_categories) - 1)]
                    with (_trade)
                        scr_inventory_add_consum_category(_category, ""aldor common uncommon"", true)
                    _fill_attempts++
                    _stock_count = script_execute(_count_fn, _trade)
                }

                with (_trade)
                {
                    repeat (5)
                        scr_inventory_add_item(o_inv_exchange_bill, id, 10000)
                }
                ds_map_set(_contract.data, ""bounty_shop_stock_ready"", true)
                ds_map_set(_contract.data, ""bounty_shop_restock_timestamp"", scr_timeGetTimestamp())
                return true
            }
        ", "scr_bounty_shop_generate_stock");

        Msl.AddFunction(@"
            function scr_bounty_shop_open()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                var _ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                var _generate = asset_get_index(""scr_bounty_shop_generate_stock"")
                if (_get_item == -1 || _ensure == -1 || _generate == -1)
                    return false
                var _contract = script_execute(_get_item, argument[0])
                if (!instance_exists(_contract) || !script_execute(_ensure, _contract))
                    return false
                if (instance_exists(o_trade_inventory) || instance_exists(o_ingame_menu_button)
                    || instance_exists(o_stash_inventory) || instance_exists(o_craftingMenu))
                    return false
                if (instance_exists(o_player) && o_player.in_battle > 0)
                {
                    if (global.language == 3)
                        scr_actionsLogAddMessage(""~r~战斗中无法打开赏金商店~/~"")
                    else
                        scr_actionsLogAddMessage(""~r~The bounty shop cannot be opened during combat~/~"")
                    return false
                }

                var _restock_timestamp = ds_map_find_value_ext(_contract.data,
                    ""bounty_shop_restock_timestamp"", scr_timeGetTimestamp())
                var _restock_hours = variable_instance_get_ext(_contract, ""Restock_Time"", 72)
                if (scr_timeGetPassed(_restock_timestamp, 2) >= _restock_hours
                    && ds_map_find_value_ext(_contract.data, ""bounty_shop_stock_ready"", false))
                {
                    ds_map_change_list(_contract.data, ""bounty_shop_stock"", __dsDebuggerListCreate())
                    ds_map_set(_contract.data, ""bounty_shop_stock_ready"", false)
                    ds_map_set(_contract.data, ""bounty_shop_gold"", 12000)
                    _contract.gold = 12000
                }

                with (_contract)
                    scr_item_select(false)
                var _trade = scr_guiCreateContainer(global.guiBaseContainerSideLeft, asset_get_index(""o_trade_inventory""))
                if (!instance_exists(_trade))
                    return false
                with (_trade)
                {
                    owner = _contract
                    event_user(0)
                }

                var _stock = ds_map_find_value(_contract.data, ""bounty_shop_stock"")
                if (ds_map_find_value_ext(_contract.data, ""bounty_shop_stock_ready"", false))
                    scr_loadContainerContent(_stock, asset_get_index(""o_trade_inventory""), -4, _trade, true, false)
                else
                    script_execute(_generate, _contract, _trade)

                var _shop_gold = ds_map_find_value_ext(_contract.data, ""bounty_shop_gold"", 12000)
                with (_trade)
                {
                    var _moneybag = scr_inventory_add_item(asset_get_index(""o_inv_moneybag_trade""))
                    if (instance_exists(_moneybag))
                    {
                        with (_moneybag)
                            scr_container_add_gold(_shop_gold)
                    }
                    event_user(1)
                    event_user(5)
                }
                _contract.is_dialog = true
                scr_gold_count()
                return true
            }
        ", "scr_bounty_shop_open");

        Msl.AddFunction(@"
            function scr_bounty_shop_add_kill_points()
            {
                var _shop_obj = asset_get_index(""o_inv_bounty_shop_contract"")
                var _ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_shop_obj == -1 || _ensure == -1)
                    return false
                var _tier = max(1, argument[0])
                var _is_boss = argument[1]
                var _gain = _is_boss ? 5 + (_tier * 3) : _tier
                var _equipment_bonus = 0
                with (o_inv_slot)
                {
                    if (equipped && variable_instance_exists(id, ""data"") && ds_exists(data, ds_type_map)
                        && ds_map_find_value_ext(data, ""bounty_equipment"", false))
                        _equipment_bonus = max(_equipment_bonus,
                            ds_map_find_value_ext(data, ""bounty_equipment_bonus"", 0))
                }
                _gain = round((_gain * (1 + clamp(_equipment_bonus, 0, 0.5))
                    * scr_bounty_get_difficulty_multiplier()) * 100) / 100
                var _updated = false
                with (o_inv_slot)
                {
                    if (object_index == _shop_obj && instance_exists(owner)
                        && owner.object_index == o_inventory && !slotDestroyed
                        && script_execute(_ensure, id))
                    {
                        var _before = ds_map_find_value_ext(data, ""bounty_shop_points"", 0)
                        var _after = min(10000, _before + _gain)
                        ds_map_set(data, ""bounty_shop_points"", _after)
                        var _rank_up_fn = asset_get_index(""scr_bounty_revamp_rank_up"")
                        if (_rank_up_fn != -1)
                            script_execute(_rank_up_fn, id, _before, _after)
                        script_execute(_ensure, id)
                        _updated = _after > _before
                    }
                }
                return _updated
            }
        ", "scr_bounty_shop_add_kill_points");

    }

    private static void AddBountyCacheFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_cache_get_price()
            {
                var _level = clamp(round(argument[0]), 1, 6)
                var _total = 0
                var _count = 0

                if (_level <= 5)
                {
                    var _tables = [global.weapons_csv, global.armor_csv]
                    for (var _table_index = 0; _table_index < array_length(_tables); _table_index++)
                    {
                        var _table = _tables[_table_index]
                        var _rows = array_height_2d(_table)
                        for (var _row = 0; _row < _rows; _row++)
                        {
                            var _tier = string_to_real(string(scr_csv_colum_parse(""Tier"", _row, _table)))
                            var _price = string_to_real(string(scr_csv_colum_parse(""Price"", _row, _table)))
                            if (_tier == _level && _price > 0)
                            {
                                _total += _price
                                _count++
                            }
                        }
                    }
                }

                var _keys = ds_map_keys_to_array(global.consum_stat_data)
                for (var _i = 0; _i < array_length(_keys); _i++)
                {
                    var _item_id = _keys[_i]
                    if (_item_id == ""bounty_cache"")
                        continue
                    var _item_data = ds_map_find_value(global.consum_stat_data, _item_id)
                    if (!ds_exists(_item_data, ds_type_map))
                        continue
                    var _cat = ds_map_find_value_ext(_item_data, ""Cat"", """")
                    var _subcat = ds_map_find_value_ext(_item_data, ""Subcat"", """")
                    var _tier = ds_map_find_value_ext(_item_data, ""tier"", 0)
                    var _price = ds_map_find_value_ext(_item_data, ""Price"", 0)
                    var _tags = ds_map_find_value_ext(_item_data, ""tags"", """")
                    var _object = asset_get_index(""o_inv_"" + _item_id)
                    var _eligible = _subcat != ""quest"" && _tags != ""special""
                        && _tags != ""special exc"" && object_exists(_object) && _price > 0
                    if (_level == 6)
                        _eligible = _eligible && _cat == ""treasure""
                    else
                        _eligible = _eligible && _cat != ""treasure"" && _tier == _level
                    if (_eligible)
                    {
                        _total += _price
                        _count++
                    }
                }

                var _fallback = [750, 1800, 4000, 8000, 16000, 30000]
                var _average = _count > 0 ? _total / _count : _fallback[_level - 1]
                if (_level == 6)
                    return max(50000, round(_average * 5))
                return max(1, round(_average * 1.2))
            }
        ", "scr_bounty_cache_get_price");

        Msl.AddFunction(@"
            function scr_bounty_cache_roll_level()
            {
                var _rank = clamp(round(argument[0]), 0, 7)
                // Every tier stays available; standing shifts the weights toward higher tiers.
                var _weights = [
                    [35, 30, 20, 10, 4, 1],
                    [25, 30, 25, 13, 6, 1],
                    [15, 25, 30, 20, 8, 2],
                    [8, 17, 30, 30, 12, 3],
                    [5, 10, 22, 35, 23, 5],
                    [3, 6, 15, 35, 33, 8],
                    [2, 4, 10, 28, 44, 12],
                    [1, 3, 8, 23, 50, 15]
                ]
                var _roll = irandom(99)
                var _threshold = 0
                for (var _level = 1; _level <= 6; _level++)
                {
                    _threshold += _weights[_rank][_level - 1]
                    if (_roll < _threshold)
                        return _level
                }
                return 6
            }
        ", "scr_bounty_cache_roll_level");

        Msl.AddFunction(@"
            function scr_bounty_cache_item_ensure()
            {
                var _item = argument[0]
                if (!instance_exists(_item) || !variable_instance_exists(_item, ""data"")
                    || !is_numeric(_item.data) || !ds_exists(_item.data, ds_type_map))
                    return false

                var _set_level = argument_count > 1
                var _level = _set_level ? argument[1]
                    : ds_map_find_value_ext(_item.data, ""bounty_cache_level"", 1)
                _level = clamp(round(_level), 1, 6)
                var _price_fn = asset_get_index(""scr_bounty_cache_get_price"")
                var _stored_price = ds_map_find_value_ext(_item.data, ""bounty_cache_price"", -1)
                if (_set_level || _stored_price <= 0)
                    _stored_price = _price_fn == -1 ? 1000 : script_execute(_price_fn, _level)

                var _names_cn = [""一级随机宝箱"", ""二级随机宝箱"", ""三级随机宝箱"",
                    ""四级随机宝箱"", ""五级随机宝箱"", ""文物随机宝箱""]
                var _names_en = [""Tier I Random Cache"", ""Tier II Random Cache"", ""Tier III Random Cache"",
                    ""Tier IV Random Cache"", ""Tier V Random Cache"", ""Artifact Random Cache""]
                var _colours = [make_colour_rgb(200, 200, 200), make_colour_rgb(89, 219, 76),
                    make_colour_rgb(76, 127, 255), make_colour_rgb(190, 105, 255),
                    make_colour_rgb(229, 193, 85), make_colour_rgb(92, 225, 220)]

                ds_map_set(_item.data, ""idName"", ""bounty_cache"")
                ds_map_set(_item.data, ""bounty_cache_level"", _level)
                ds_map_set(_item.data, ""bounty_cache_price"", _stored_price)
                ds_map_set(_item.data, ""Colour"", _colours[_level - 1])
                ds_map_set(_item.data, ""identified"", true)
                var _loot_object = asset_get_index(""o_loot_bounty_cache"")
                with (_item)
                {
                    idName = ""bounty_cache""
                    name = global.language == 3 ? _names_cn[_level - 1] : _names_en[_level - 1]
                    base_price = _stored_price
                    price = base_price
                    can_stack = false
                    charge = 0
                    delete_after_use = false
                    can_equip = false
                    additional_category = ""BountyCache""
                    if (object_index == _loot_object)
                    {
                        sprite_index = asset_get_index(""s_loot_bounty_cache_lv"" + string(_level))
                        image_index = 0
                    }
                    else
                    {
                        // o_inv_slot.Draw uses sprite_index as the scaled underlay and s_index as the item art.
                        // Writing the cache art to sprite_index creates the oversized duplicate background.
                        s_index = asset_get_index(""s_inv_bounty_cache_lv"" + string(_level))
                        i_index = 0
                    }
                    image_speed = 0
                    if (global.language == 3)
                    {
                        mid_text = _level == 6 ? ""右键打开，优先获得未收录的非任务文物；全部收录后随机获得一件非任务文物。""
                            : ""右键打开，随机获得一件同等级装备或普通物品。""
                        desc = ""赏金商会密封的随机宝箱。若背包空间不足，奖励会掉落在角色附近。""
                    }
                    else
                    {
                        mid_text = _level == 6 ? ""Right-click for an uncollected non-quest artifact, or a random one after completing the collection.""
                            : ""Right-click to receive equipment or an ordinary item of the same tier.""
                        desc = ""A sealed cache from the Bounty Guild. Rewards drop nearby if the inventory is full.""
                    }
                    if (_level >= 3 && _level <= 5)
                    {
                        var _progress_fn = asset_get_index(""scr_bounty_revamp_unique_progress"")
                        if (_progress_fn != -1)
                        {
                            var _progress = script_execute(_progress_fn, _level)
                            if (_progress[1] > 0 && _progress[0] == _progress[1])
                                mid_text += chr(10) + (global.language == 3
                                    ? ""~lg~该阶独一无二已收齐，按普通规则开奖~/~""
                                    : ""~lg~This tier's Unique collection is complete; ordinary rewards apply~/~"")
                            else
                                mid_text += chr(10) + (global.language == 3
                                    ? ""有概率获得~dp~独一无二~/~的物品。""
                                    : ""May contain a ~dp~Unique~/~ item."")
                        }
                    }
                    ds_map_set(data, ""Name"", name)
                }
                var _quote_fn = asset_get_index(""scr_bounty_shop_update_special_price"")
                if (_quote_fn != -1)
                    script_execute(_quote_fn, _item)
                return true
            }
        ", "scr_bounty_cache_item_ensure");

        Msl.AddFunction(@"
            function scr_bounty_cache_find_unique_equipment()
            {
                var _level = round(argument[0])
                if (_level < 3 || _level > 5)
                    return """"
                var _pool_fn = asset_get_index(""scr_bounty_revamp_unique_pool"")
                if (_pool_fn == -1)
                    return """"
                var _pool = script_execute(_pool_fn, _level)
                var _candidates = _pool[1]
                if (array_length(_candidates) > 0)
                    return _candidates[irandom(array_length(_candidates) - 1)]
                return """"
            }
        ", "scr_bounty_cache_find_unique_equipment");

        Msl.AddFunction(@"
            function scr_bounty_cache_find_consum()
            {
                var _level = clamp(round(argument[0]), 1, 6)
                var _candidates = []
                if (_level == 6)
                {
                    // Use the same selector as vanilla treasure slots. It excludes quest/special
                    // entries and treasures already recorded by the base game.
                    repeat (20)
                    {
                        var _vanilla_candidate = scr_weapon_array_get_consum(""treasure"", """", true, -4)
                        if (_vanilla_candidate == -4)
                            break
                        var _vanilla_object = asset_get_index(""o_inv_"" + _vanilla_candidate)
                        if (_vanilla_candidate != ""bounty_cache"" && object_exists(_vanilla_object))
                            return [_vanilla_candidate, true]
                    }

                    var _pool_fn = asset_get_index(""scr_bounty_revamp_artifact_pool"")
                    if (_pool_fn == -1)
                        return ["""", false]
                    var _pool = script_execute(_pool_fn)
                    // Once vanilla has no unseen treasure left, preserve the cache's documented
                    // duplicate fallback without registering the duplicate a second time.
                    _candidates = _pool[0]
                    return array_length(_candidates) > 0
                        ? [_candidates[irandom(array_length(_candidates) - 1)], false]
                        : ["""", false]
                }
                var _keys = ds_map_keys_to_array(global.consum_stat_data)
                for (var _i = 0; _i < array_length(_keys); _i++)
                {
                    var _item_id = _keys[_i]
                    if (_item_id == ""bounty_cache"")
                        continue
                    var _item_data = ds_map_find_value(global.consum_stat_data, _item_id)
                    if (!ds_exists(_item_data, ds_type_map))
                        continue
                    var _cat = ds_map_find_value_ext(_item_data, ""Cat"", """")
                    var _subcat = ds_map_find_value_ext(_item_data, ""Subcat"", """")
                    var _tier = ds_map_find_value_ext(_item_data, ""tier"", 0)
                    var _tags = ds_map_find_value_ext(_item_data, ""tags"", """")
                    var _object = asset_get_index(""o_inv_"" + _item_id)
                    if (_subcat == ""quest"" || !object_exists(_object))
                        continue
                    if (_tier == _level && _cat != ""treasure"" && _tags != ""special"" && _tags != ""special exc"")
                    {
                        array_push(_candidates, _item_id)
                    }
                }
                if (array_length(_candidates) > 0)
                    return [_candidates[irandom(array_length(_candidates) - 1)], false]
                return ["""", false]
            }
        ", "scr_bounty_cache_find_consum");

        Msl.AddFunction(@"
            function scr_bounty_cache_open()
            {
                var _get_item = asset_get_index(""scr_bounty_pouch_get_item"")
                var _ensure = asset_get_index(""scr_bounty_cache_item_ensure"")
                var _find_consum = asset_get_index(""scr_bounty_cache_find_consum"")
                var _find_unique = asset_get_index(""scr_bounty_cache_find_unique_equipment"")
                if (_get_item == -1 || _ensure == -1 || _find_consum == -1 || _find_unique == -1)
                    return false
                var _cache = script_execute(_get_item, argument[0])
                if (!instance_exists(_cache) || !script_execute(_ensure, _cache))
                    return false
                if (!instance_exists(_cache.owner) || _cache.owner.object_index == o_trade_inventory)
                    return false

                var _level = ds_map_find_value_ext(_cache.data, ""bounty_cache_level"", 1)
                var _reward_kind = """"
                var _reward_id = """"
                var _reward_quality = 1
                var _record_artifact = false
                if (_level >= 3 && _level <= 5 && random(1) < scr_bounty_get_chance(0.12))
                {
                    _reward_id = script_execute(_find_unique, _level)
                    if (_reward_id != """")
                    {
                        _reward_kind = ""equipment""
                        _reward_quality = 6
                    }
                }
                // An empty same-tier Unique pool falls back to the original reward rules.
                if (_reward_kind == """" && _level <= 5 && random(1) < scr_bounty_get_chance(0.65))
                {
                    __dsDebuggerListClear(global.item_buffer)
                    _reward_id = scr_find_weapon_params(
                        _level, _level, ""all"", ""all"",
                        ""aldor common uncommon rare brynn aldwynn maen elven nistra fjall skadia magic"",
                        false, ""all"", true)
                    if (!__is_undefined(_reward_id) && _reward_id != -4 && _reward_id != """")
                        _reward_kind = ""equipment""
                }
                if (_reward_kind == """")
                {
                    var _consum_result = script_execute(_find_consum, _level)
                    _reward_id = _consum_result[0]
                    _record_artifact = _consum_result[1]
                    if (_reward_id != """")
                        _reward_kind = ""consumable""
                }
                if (_reward_kind == """" && _level <= 5)
                {
                    __dsDebuggerListClear(global.item_buffer)
                    _reward_id = scr_find_weapon_params(
                        _level, _level, ""all"", ""all"",
                        ""aldor common uncommon rare brynn aldwynn maen elven nistra fjall skadia magic"",
                        false, ""all"", true)
                    if (!__is_undefined(_reward_id) && _reward_id != -4 && _reward_id != """")
                        _reward_kind = ""equipment""
                }

                if (_reward_kind == """")
                {
                    if (global.language == 3)
                        scr_actionsLogAddMessage(""~r~随机宝箱未找到有效奖励，宝箱未消耗~/~"")
                    else
                        scr_actionsLogAddMessage(""~r~No valid cache reward was found; the cache was not consumed~/~"")
                    return false
                }

                with (_cache)
                    scr_item_select(false)
                scr_item_destroy(_cache, false)
                var _reward = -4
                if (_reward_kind == ""equipment"")
                {
                    with (o_inventory)
                        _reward = scr_inventory_add_weapon(_reward_id, _reward_quality, true, true, true, true)
                }
                else
                {
                    var _reward_object = asset_get_index(""o_inv_"" + _reward_id)
                    with (o_inventory)
                        _reward = scr_inventory_add_item(
                            _reward_object, id, -4, true, -4, true,
                            _record_artifact, _record_artifact)
                }

                var _dropped = !instance_exists(_reward)
                if (global.language == 3)
                {
                    if (_dropped)
                        scr_actionsLogAddMessage(""~y~随机宝箱：~/~ 奖励已生成，背包空间不足时会掉落在角色附近"")
                    else
                        scr_actionsLogAddMessage(""~y~随机宝箱：~/~ 奖励已放入背包"")
                }
                else
                {
                    if (_dropped)
                        scr_actionsLogAddMessage(""~y~Random Cache:~/~ reward generated and dropped nearby if inventory space was insufficient"")
                    else
                        scr_actionsLogAddMessage(""~y~Random Cache:~/~ reward added to the inventory"")
                }
                scr_allturn()
                return true
            }
        ", "scr_bounty_cache_open");

        Msl.AddFunction(@"
            function scr_bounty_shop_count_stock()
            {
                var _trade = argument[0]
                var _count = 0
                with (o_inv_slot)
                {
                    if (instance_exists(owner) && owner == _trade && !slotDestroyed
                        && object_index != o_inv_moneybag_trade)
                        _count++
                }
                return _count
            }
        ", "scr_bounty_shop_count_stock");
    }

    private static void PatchInventoryCellParamForBountyMoneybag()
    {
        Msl.LoadGML("gml_GlobalScript_scr_inventory_get_cell_param")
           .MatchFrom("var _cellsDataArray = -1")
           .InsertBelow(@"
    if (argument0 == asset_get_index(""o_inv_bounty_moneybag""))
    {
        var _bp_cell_type = " + GoldContentTypeAsset + @"
        if (variable_instance_exists(id, ""data"")
            && ds_exists(data, ds_type_map)
            && ds_map_find_value_ext(data, ""bp_level"", 1) >= 4)
            _bp_cell_type = asset_get_index(""o_inv_slot"")
        return [[5, 4, _bp_cell_type]]
    }
    if (argument0 == asset_get_index(""o_inv_bounty_basket""))
    {
        var _bp_basket_type = asset_get_index(""o_inv_slot"")
        return [[3, 3, _bp_basket_type], [3, 3, _bp_basket_type], [3, 3, _bp_basket_type], [3, 3, _bp_basket_type]]
    }")
           .Save();
    }

    private static void PatchNestedBountyContainers()
    {
        Msl.LoadGML("gml_GlobalScript_scr_item_can_add_to_container")
           .MatchFrom("var _container_object = argument0.object_index")
           .InsertAbove(@"
    var _bp_target_object = argument0.object_index
    var _bp_random_container = _bp_target_object == asset_get_index(""o_inv_bounty_basket"")
    if (_bp_target_object == asset_get_index(""o_inv_bounty_moneybag"")
        && variable_instance_exists(argument0, ""data"") && is_numeric(argument0.data)
        && ds_exists(argument0.data, ds_type_map)
        && ds_map_find_value_ext(argument0.data, ""bp_level"", 1) >= 4)
        _bp_random_container = true

    if (_bp_random_container)
    {
        var _bp_nested_container = argument1.object_index == asset_get_index(""o_inv_bounty_moneybag"")
            || argument1.object_index == asset_get_index(""o_inv_bounty_basket"")
            || argument1.object_index == asset_get_index(""o_inv_bounty_shop_contract"")
        if (!_bp_nested_container && variable_instance_exists(argument1, ""data"")
            && is_numeric(argument1.data) && ds_exists(argument1.data, ds_type_map))
        {
            var _bp_nested_list = ds_map_find_value_ext(argument1.data, ""lootList"", -4)
            _bp_nested_container = ds_exists(_bp_nested_list, ds_type_list)
        }

        if (_bp_nested_container)
            return false
    }

")
           .Save();
    }

    // 4) 背包格子底色：scr_qualityBgDraw 顶部有 `if (arg2 != -4 && !__is_undefined(_quality))`，
    //    消耗品钱袋的 data 没有 quality 字段，原版分支永远不画背景。
    //    所以在函数最前面短路：按 idName 直接绘制金色底纹后 exit。
    private static void PatchBountyMoneybagQualityBackground()
    {
        Msl.LoadGML("gml_GlobalScript_scr_qualityBgDraw")
           .MatchFrom("var _quality = ds_map_find_value(data, \"quality\")")
           .InsertAbove(@"
    var _idName_bp = ds_map_find_value_ext(data, ""idName"", """")
    var _bp_gold_background = _idName_bp == ""BountyMoneybag"" || _idName_bp == ""bounty_basket""
        || ds_map_find_value_ext(data, ""bounty_equipment"", false)
    if (_bp_gold_background && argument2 != -4)
    {
        var _bp_bg = make_color_rgb(74, 59, 29)
        var _bp_tint = make_color_rgb(143, 110, 43)
        draw_sprite_ext(s_point, 0, argument0, argument1, sprite_get_width(argument2), sprite_get_height(argument2), 0, _bp_bg, 1)
        draw_sprite_ext(argument2, 0, argument0, argument1, 1, 1, 0, _bp_tint, 0.3)
        exit
    }
")
           .Save();
    }

    // 4.5) “不可卖”：在 scr_is_buying 中段对 BountyMoneybag 纵向接管，直接返回 false。
    //      trade_message 复用 vanilla “商人不感兴趣”文案（context_menu#37），
    //      与 base_price==0 / lootList 非空 同类提示，不需额外本地化。
    //      锚点选 `var _item_id = idName` —— 纯字面赋值行，不会被 MSL 反编译改写
    //      （早期用 `if (!ds_map_find_value(data, "identified"))` 作锚 → MSL 视图与
    //      unt6 转储不一致，MatchFrom 失败。详见 msl-decompile-view-mismatch.md）。
    private static void PatchScrIsBuyingForBountyMoneybag()
    {
        Msl.LoadGML("gml_GlobalScript_scr_is_buying")
           .MatchFrom("var _item_id = idName")
           .InsertAbove(@"
    var _bp_protected_trade_item = object_index == asset_get_index(""o_inv_bounty_moneybag"")
        || object_index == asset_get_index(""o_inv_bounty_basket"")
        || object_index == asset_get_index(""o_inv_bounty_shop_contract"")
        || object_index == asset_get_index(""o_inv_bounty_cache"")
        || object_index == asset_get_index(""o_inv_recipe_bounty_basket_recipe"")
    if (!_bp_protected_trade_item && variable_instance_exists(id, ""idName""))
    {
        _bp_protected_trade_item = idName == ""BountyMoneybag"" || idName == ""bounty_basket""
            || idName == ""bounty_shop_contract"" || idName == ""bounty_cache""
            || idName == ""recipe_bounty_basket_recipe""
    }
    if (!_bp_protected_trade_item && variable_instance_exists(id, ""data"")
        && is_numeric(data) && ds_exists(data, ds_type_map))
        _bp_protected_trade_item = ds_map_find_value_ext(data, ""bounty_equipment"", false)

    if (_bp_protected_trade_item)
    {
        trade_message = ds_list_find_value(global.context_menu, 37)
        return false;
    }
")
           .Save();
    }

    private static void PatchBountyEquipmentLifecycle()
    {
        Msl.LoadGML("gml_Object_o_inv_slot_Alarm_0")
            .MatchFrom("DamageType = ds_map_find_value(data, \"DamageType\")")
            .InsertBelow(@"
var _bounty_equipment_ensure = asset_get_index(""scr_bounty_equipment_ensure"")
if (_bounty_equipment_ensure != -1)
    script_execute(_bounty_equipment_ensure, id)
")
            .Save();

        Msl.LoadGML("gml_Object_o_skill_enchantment_Other_20")
            .MatchFrom("can_pick = false")
            .InsertAbove(@"
        if (image_alpha == 1 && variable_instance_exists(id, ""data"")
            && is_numeric(data) && ds_exists(data, ds_type_map)
            && ds_map_find_value_ext(data, ""bounty_equipment"", false))
            image_alpha = 0.25
")
            .Save();

        Msl.LoadGML("gml_Object_o_skill_repair_item_master_Other_20")
            .MatchFrom("can_pick = false")
            .InsertAbove(@"
    if (variable_instance_exists(id, ""data"") && is_numeric(data)
        && ds_exists(data, ds_type_map)
        && ds_map_find_value_ext(data, ""bounty_equipment"", false)
        && instance_exists(owner) && owner.object_index != o_trade_inventory)
    {
        var _bounty_max_dur = ds_map_find_value_ext(data, ""MaxDuration"", 0)
        var _bounty_dur = math_round(ds_map_find_value_ext(data, ""Duration"", _bounty_max_dur))
        var _bounty_material = ds_map_find_value_ext(data, ""Material"", """")
        var _bounty_material_ok = false
        for (var _bounty_mat_i = 0; _bounty_mat_i < array_length(_material_spec); _bounty_mat_i++)
        {
            if (_material_spec[_bounty_mat_i] == ""all"" || _material_spec[_bounty_mat_i] == _bounty_material)
            {
                _bounty_material_ok = true
                break
            }
        }
        if (_bounty_max_dur > 0 && _bounty_dur < _bounty_max_dur
            && _bounty_material_ok
            && !scr_npc_check_item_stolen_location(o_trade_inventory.owner))
            image_alpha = 1
    }
")
            .Save();
    }

    // 4.6) 复用暗幕的上下文菜单方案：未满级时始终显示“升级”，未装满时置灰并显示条件。
    private static void InjectBountyPouchUpgradeContextMenu()
    {
        Msl.LoadGML("gml_GlobalScript_scr_create_context_menu")
            .MatchFrom("if (_size == 0)")
            .InsertAbove($@"
                var _bp_show_upgrade = asset_get_index(""scr_bounty_pouch_should_show_upgrade"")
                var _bp_can_upgrade_fn = asset_get_index(""scr_bounty_pouch_can_upgrade"")
                var _bp_requirement_fn = asset_get_index(""scr_bounty_pouch_get_upgrade_requirement_text"")
                if (_bp_show_upgrade != -1 && script_execute(_bp_show_upgrade, interact_id))
                {{
                    var _bp_can_upgrade = _bp_can_upgrade_fn != -1 && script_execute(_bp_can_upgrade_fn, interact_id)
                    if (global.language == 3)
                        ds_list_add(context_name, ""{UpgradeActionKey}"", ""升级"")
                    else
                        ds_list_add(context_name, ""{UpgradeActionKey}"", ""Upgrade"")

                    if (_bp_can_upgrade)
                        ds_list_add(context_desc, 1, 0)
                    else if (_bp_requirement_fn != -1)
                        ds_list_add(context_desc, 0, script_execute(_bp_requirement_fn, interact_id))
                    else
                        ds_list_add(context_desc, 0, 0)

                    _size = ds_list_size(context_name)
                }}
            ")
            .Save();

        Msl.LoadGML("gml_Object_o_context_button_Mouse_4")
            .MatchFrom("case \"Repair\":")
            .InsertAbove($@"
        case ""{UpgradeActionKey}"":
            var _bp_upgrade_fn = asset_get_index(""scr_bounty_pouch_upgrade"");
            if (_bp_upgrade_fn != -1)
                script_execute(_bp_upgrade_fn, interact_id);
            break;
            ")
            .Save();
    }

    private static void InjectBountyShopContextMenu()
    {
        Msl.LoadGML("gml_GlobalScript_scr_create_context_menu")
            .MatchFrom("if (_size == 0)")
            .InsertAbove($@"
                var _shop_open_fn = asset_get_index(""scr_bounty_shop_open"")
                if (_shop_open_fn != -1 && variable_instance_exists(interact_id, ""data"")
                    && ds_map_find_value_ext(interact_id.data, ""idName"", """") == ""bounty_shop_contract"")
                {{
                    if (global.language == 3)
                        ds_list_add(context_name, ""{BountyShopActionKey}"", ""打开商店"")
                    else
                        ds_list_add(context_name, ""{BountyShopActionKey}"", ""Open Shop"")
                    ds_list_add(context_desc, 1, 0)
                    _size = ds_list_size(context_name)
                }}
            ")
            .Save();

        Msl.LoadGML("gml_Object_o_context_button_Mouse_4")
            .MatchFrom("case \"Repair\":")
            .InsertAbove($@"
        case ""{BountyShopActionKey}"":
            var _shop_open = asset_get_index(""scr_bounty_shop_open"");
            if (_shop_open != -1)
                script_execute(_shop_open, interact_id);
            break;
            ")
            .Save();
    }

    private static void InjectBountyCacheContextMenu()
    {
        Msl.LoadGML("gml_GlobalScript_scr_create_context_menu")
            .MatchFrom("if (_size == 0)")
            .InsertAbove($@"
                var _cache_open_fn = asset_get_index(""scr_bounty_cache_open"")
                if (_cache_open_fn != -1 && variable_instance_exists(interact_id, ""data"")
                    && ds_map_find_value_ext(interact_id.data, ""idName"", """") == ""bounty_cache"")
                {{
                    if (global.language == 3)
                        ds_list_add(context_name, ""{BountyCacheActionKey}"", ""打开宝箱"")
                    else
                        ds_list_add(context_name, ""{BountyCacheActionKey}"", ""Open Cache"")
                    ds_list_add(context_desc, 1, 0)
                    _size = ds_list_size(context_name)
                }}
            ")
            .Save();

        Msl.LoadGML("gml_Object_o_context_button_Mouse_4")
            .MatchFrom("case \"Repair\":")
            .InsertAbove($@"
        case ""{BountyCacheActionKey}"":
            var _cache_open = asset_get_index(""scr_bounty_cache_open"");
            if (_cache_open != -1)
                script_execute(_cache_open, interact_id);
            break;
            ")
            .Save();
    }

    private static void PatchBountyShopTradeLifecycle()
    {
        Msl.LoadGML("gml_Object_o_trade_inventory_Other_13")
            .MatchFrom("event_inherited()")
            .InsertAbove(@"
                if (instance_exists(owner) && variable_instance_exists(owner, ""data"")
                    && ds_map_find_value_ext(owner.data, ""idName"", """") == ""bounty_shop_contract"")
                {
                    var _shop_contract = owner
                    var _shop_trade = id
                    bounty_shop_closing = true
                    var _shop_gold = 0
                    with (o_inv_moneybag_trade)
                    {
                        if (owner == _shop_trade)
                        {
                            _shop_gold = ds_map_find_value_ext(data, ""Stack"", 0)
                            scr_item_destroy(id, false)
                        }
                    }

                    ds_map_set(_shop_contract.data, ""bounty_shop_gold"", _shop_gold)
                    var _shop_stock = ds_map_find_value(_shop_contract.data, ""bounty_shop_stock"")
                    scr_save_item(_shop_stock, _shop_trade, true, false)
                    ds_map_set(_shop_contract.data, ""bounty_shop_stock_ready"", true)
                    _shop_contract.gold = _shop_gold

                    with (o_inv_slot)
                    {
                        image_alpha = 1
                        can_pick = true
                    }
                    scr_gold_count()
                    exit
                }
            ")
            .Save();

        Msl.LoadGML("gml_GlobalScript_scr_trade_item")
            .MatchFrom("var _owner = o_trade_inventory.owner")
            .InsertBelow(@"
    if (instance_exists(_owner) && variable_instance_exists(_owner, ""data"")
        && ds_map_find_value_ext(_owner.data, ""idName"", """") == ""bounty_shop_contract"")
        return;
            ")
            .Save();
    }

    private static void PatchBountyShopTradePrices()
    {
        Msl.LoadGML("gml_Object_o_inv_slot_Step_0")
            .MatchFrom("if (image_alpha == 1 && owner.object_index != o_trade_inventory)")
            .InsertAbove(@"
            if (instance_exists(_owner) && variable_instance_exists(_owner, ""data"")
                && ds_map_find_value_ext(_owner.data, ""idName"", """") == ""bounty_shop_contract"")
            {
                // This code is already inside vanilla's hover/equipped/selected price branch.
                // Special quotes therefore avoid an unconditional per-slot Step hook.
                if (!scr_bounty_shop_update_special_price(id))
                {
                    var _shop_multiplier = owner.object_index == o_trade_inventory
                        ? _owner.bounty_shop_buy_multiplier
                        : _owner.bounty_shop_sell_multiplier
                    price = max(1, math_round(base_price * _stack_mod * _shop_multiplier
                        * _durable_price * _props_mod))
                }
            }
            ")
            .Save();
    }

    private static void PatchBountyShopRestockTime()
    {
        Msl.LoadGML("gml_GlobalScript_scr_npc_restock_time_get")
            .MatchFrom("var _restock_time_individual = 99999999")
            .InsertAbove(@"
    if (instance_exists(argument0) && variable_instance_exists(argument0, ""data"")
        && is_numeric(argument0.data) && ds_exists(argument0.data, ds_type_map)
        && ds_map_find_value_ext(argument0.data, ""idName"", """") == ""bounty_shop_contract"")
    {
        var _bounty_restock_timestamp = ds_map_find_value_ext(argument0.data,
            ""bounty_shop_restock_timestamp"", scr_timeGetTimestamp())
        var _bounty_restock_hours = variable_instance_get_ext(argument0, ""Restock_Time"", 72)
        return max(0, _bounty_restock_hours - scr_timeGetPassed(_bounty_restock_timestamp, 2)) / 24
    }
            ")
            .Save();
    }

    private static void AddBountyBasketCrafting()
    {
        const string recipeTable = "gml_GlobalScript_table_recipes_craft";
        List<string> recipes = ModLoader.GetTable(recipeTable);
        string recipeRow = BountyBasketRecipeKey
            + ";advanced;craftkit, workbench;BountyRandomPouch;backpack_treasure;diamond;gold_nugget;silver_nugget;1;200;PoI Find;";
        if (!recipes.Any(line => line.StartsWith(BountyBasketRecipeKey + ";", StringComparison.Ordinal)))
        {
            int insertAt = recipes.FindLastIndex(line => line.Contains(";advanced;", StringComparison.Ordinal));
            recipes.Insert(insertAt < 0 ? recipes.Count : insertAt + 1, recipeRow);
            ModLoader.SetTable(recipes, recipeTable);
        }

        List<string> itemNames = ModLoader.GetTable("gml_GlobalScript_table_items");
        if (itemNames.Count > 0
            && !itemNames.Any(line => line.StartsWith("BountyRandomPouch;", StringComparison.Ordinal)))
        {
            int columnCount = itemNames[0].Split(';').Length;
            string[] row = Enumerable.Repeat("Random Pouch", columnCount).ToArray();
            row[0] = "BountyRandomPouch";
            if (columnCount > 3)
                row[3] = "随机钱袋";
            int anchor = itemNames.FindIndex(line => line.StartsWith(";consum_name;consum_name;", StringComparison.Ordinal));
            itemNames.Insert(anchor < 0 ? itemNames.Count : anchor + 1, string.Join(';', row));
            ModLoader.SetTable(itemNames, "gml_GlobalScript_table_items");
        }

        if (itemNames.Count > 0
            && !itemNames.Any(line => line.StartsWith(BountyBasketRecipeKey + ";", StringComparison.Ordinal)))
        {
            int columnCount = itemNames[0].Split(';').Length;
            string[] row = Enumerable.Repeat("Forge Random Treasure Backpack", columnCount).ToArray();
            row[0] = BountyBasketRecipeKey;
            if (columnCount > 3)
                row[3] = "随机寻宝背包";
            int anchor = itemNames.FindIndex(line => line.StartsWith(";consum_name;consum_name;", StringComparison.Ordinal));
            itemNames.Insert(anchor < 0 ? itemNames.Count : anchor + 1, string.Join(';', row));
            ModLoader.SetTable(itemNames, "gml_GlobalScript_table_items");
        }

        Msl.LoadGML("gml_Object_o_craftingConsumsMenu_Other_14")
            .MatchFrom("if (idName == \"caravan_fodder\")")
            .InsertAbove(@"
                if (idName == ""bounty_basket_recipe"")
                {
                    var _basket_obj = asset_get_index(""o_inv_bounty_basket"")
                    if (_basket_obj != -1)
                    {
                        var _new_basket = scr_inventory_add_item(_basket_obj, id, -4, true, -4, false)
                        if (instance_exists(_new_basket))
                        {
                            with (_new_basket)
                            {
                                sh_diss = 200
                                _target = id
                                if (!scr_inventory_add(other.id, id, [other.consumsContainer]))
                                {
                                    forced_drop = true
                                    event_user(15)
                                    _target = loot_object
                                }
                            }

                            var _size = array_length(item_array)
                            for (var _i = 0; _i < _size; _i++)
                            {
                                with (item_array[_i])
                                {
                                    if (object_index == o_inv_craftkit)
                                    {
                                        if (!other.workbench)
                                        {
                                            charge--
                                            if (charge <= 0)
                                                scr_item_destroy()
                                        }
                                    }
                                    else if (can_stack && stack >= 2)
                                    {
                                        stack--
                                        scr_item_stack_build()
                                    }
                                    else
                                    {
                                        scr_item_destroy()
                                    }
                                }
                            }

                            audio_play_sound(snd_skill_craft, 6, 0)
                            audio_play_sound(snd_level_up, 6, 0)
                            _xp = string_to_real(ds_map_find_value(_data, ""XP""))
                            var _xp_list = scr_atr(""recipesConsumsXpList"")
                            if (instance_exists(o_pass_skill_resourcefulness) && o_pass_skill_resourcefulness.is_open)
                                _xp *= 2
                            if (ds_list_find_index(_xp_list, ""bounty_basket_recipe"") < 0)
                            {
                                ds_list_add(_xp_list, ""bounty_basket_recipe"")
                                _xp *= 5
                            }
                        }
                    }
                    _object = 0
                }
            ")
            .Save();
    }

    // 5) 落地贴图元数据（对齐 vanilla s_loot_moneybag）：15×14 / Origin(7,7) /
    //    IsSpecialType / 15 FPS / AxisAlignedRect / BBoxMode=0。
    //    MSL 自动导入 PNG 默认 IsSpecialType=false、Origin=(0,0)，不补会导致点击热
    //    区错位 / 视觉偏移。
    private static void ConfigureBountyLootSprite()
    {
        string[] spriteNames =
        {
            "s_loot_bounty_pouch_lv1",
            "s_loot_bounty_pouch_lv2",
            "s_loot_bounty_pouch_lv3",
            "s_loot_bounty_pouch_lv4"
        };

        foreach (string spriteName in spriteNames)
        {
            UndertaleSprite spr = Msl.GetSprite(spriteName);
            if (spr == null) continue;
            spr.OriginX = 7;
            spr.OriginY = 7;
            spr.IsSpecialType = true;
            spr.SVersion = 3;
            spr.SSpriteType = UndertaleSprite.SpriteType.Normal;
            spr.GMS2PlaybackSpeed = 15f;
            spr.GMS2PlaybackSpeedType = AnimSpeedType.FramesPerSecond;
            spr.SepMasks = UndertaleSprite.SepMaskType.AxisAlignedRect;
            spr.BBoxMode = 0;
            spr.CollisionMasks.Clear();
        }
    }

    // 交易栏头像区域按 40x40 像素绘制。该单帧占位图可由作者直接替换同名 PNG。
    private static void ConfigureBountyShopAvatarSprite()
    {
        UndertaleSprite spr = Msl.GetSprite("s_bounty_shop_avatar");
        if (spr == null) return;
        spr.OriginX = 0;
        spr.OriginY = 0;
        spr.IsSpecialType = true;
        spr.SVersion = 3;
        spr.SSpriteType = UndertaleSprite.SpriteType.Normal;
        spr.GMS2PlaybackSpeed = 1f;
        spr.GMS2PlaybackSpeedType = AnimSpeedType.FramesPerGameFrame;
        spr.SepMasks = UndertaleSprite.SepMaskType.AxisAlignedRect;
        spr.BBoxMode = 0;
        spr.CollisionMasks.Clear();
    }

    private static void ConfigureBountyCacheSprites()
    {
        for (int level = 1; level <= 6; level++)
        {
            UndertaleSprite inventory = Msl.GetSprite($"s_inv_bounty_cache_lv{level}");
            if (inventory != null)
                NormalizeBountySprite(inventory, 54, 54, 0, 0);

            UndertaleSprite loot = Msl.GetSprite($"s_loot_bounty_cache_lv{level}");
            if (loot != null)
                NormalizeBountySprite(loot, 16, 16, 8, 8);
        }
    }

    private static void ConfigureBountyContractSprites()
    {
        UndertaleSprite inventory = Msl.GetSprite("s_inv_bounty_shop_contract");
        if (inventory != null)
            NormalizeBountySprite(inventory, 27, 27, 0, 0);

        UndertaleSprite loot = Msl.GetSprite("s_loot_bounty_shop_contract");
        if (loot != null)
            NormalizeBountySprite(loot, 16, 16, 8, 8);
    }

    private static void NormalizeBountySprite(
        UndertaleSprite sprite,
        int width,
        int height,
        int originX,
        int originY)
    {
        sprite.Width = (uint)width;
        sprite.Height = (uint)height;
        sprite.MarginLeft = 0;
        sprite.MarginTop = 0;
        sprite.MarginRight = width - 1;
        sprite.MarginBottom = height - 1;
        sprite.OriginX = originX;
        sprite.OriginY = originY;
        sprite.Transparent = true;
        sprite.Smooth = false;
        sprite.Preload = false;
        sprite.IsSpecialType = true;
        sprite.SVersion = 3;
        sprite.SSpriteType = UndertaleSprite.SpriteType.Normal;
        sprite.V3NineSlice ??= new UndertaleSprite.NineSlice();
        sprite.GMS2PlaybackSpeed = 1f;
        sprite.GMS2PlaybackSpeedType = AnimSpeedType.FramesPerGameFrame;
        sprite.SepMasks = UndertaleSprite.SepMaskType.AxisAlignedRect;
        sprite.BBoxMode = 0;
        sprite.CollisionMasks.Clear();

        ushort frameWidth = checked((ushort)width);
        ushort frameHeight = checked((ushort)height);
        foreach (UndertaleSprite.TextureEntry frame in sprite.Textures)
        {
            UndertaleTexturePageItem page = frame.Texture;
            if (page == null)
                continue;

            page.TargetWidth = frameWidth;
            page.TargetHeight = frameHeight;
            page.BoundingWidth = frameWidth;
            page.BoundingHeight = frameHeight;
        }
    }

    // 7) 背包贴图元数据（参考 vanilla s_inv_moneybag）：2 帧（满 / 空），
    //    IsSpecialType=true、15 FPS，否则空 / 满帧切换失效。
    private static void ConfigureBountyMoneybagSprite()
    {
        string[] spriteNames =
        {
            "s_inv_bounty_pouch_lv1",
            "s_inv_bounty_pouch_lv2",
            "s_inv_bounty_pouch_lv3",
            "s_inv_bounty_pouch_lv4"
        };

        foreach (string spriteName in spriteNames)
        {
            UndertaleSprite spr = Msl.GetSprite(spriteName);
            if (spr == null) continue;
            spr.OriginX = 0;
            spr.OriginY = 0;
            spr.IsSpecialType = true;
            spr.SVersion = 3;
            spr.SSpriteType = UndertaleSprite.SpriteType.Normal;
            spr.GMS2PlaybackSpeed = 15f;
            spr.GMS2PlaybackSpeedType = AnimSpeedType.FramesPerSecond;
            spr.SepMasks = UndertaleSprite.SepMaskType.AxisAlignedRect;
            spr.BBoxMode = 0;
            spr.CollisionMasks.Clear();
        }
    }

    // 8) 狩猎赏金函数：查找玩家背包内的赏金钱袋，按 boss/tier/faction 计算金额，
    //    调用 scr_container_add_gold(amount)；新版默认 purse 对象是 o_inv_moneybag，该函数返回未塞下的金额
    //    （leftover），作为唯一可靠的判満口；满袋节流提示（30s 一条）。
    //    幂等：通过敌人实例上的 bounty_pouch_rewarded 标记去重。
    //    另加一个无参 wrapper，供 o_enemy_Destroy_0 的字节码注入直接调用。
    private static void AddBountyHuntRewardFunction()
    {
        Msl.AddFunction(@"
            function scr_bounty_hunt_reward()
            {
                var _enemy = argument[0]
                if (!instance_exists(_enemy)) return;

                if (variable_instance_exists(_enemy, ""bounty_pouch_rewarded""))
                    return;
                variable_instance_set(_enemy, ""bounty_pouch_rewarded"", true)

                // —— 钱袋与商店契约分别检测：契约可独立累计击杀点数 ——
                var _bounty_obj = asset_get_index(""o_inv_bounty_moneybag"")
                var _basket_obj = asset_get_index(""o_inv_bounty_basket"")
                var _shop_obj = asset_get_index(""o_inv_bounty_shop_contract"")
                var _has_bag = false
                var _has_shop = false
                with (o_inv_slot)
                {
                    if (variable_instance_exists(id, ""owner"") && instance_exists(owner)
                        && owner.object_index == o_inventory
                        && variable_instance_exists(id, ""slotDestroyed"") && !slotDestroyed)
                    {
                        if (object_index == _bounty_obj || object_index == _basket_obj)
                            _has_bag = true
                        else if (object_index == _shop_obj)
                            _has_shop = true
                    }
                }
                if (!_has_bag && !_has_shop) return;

                // —— boss 判定（只决定金额）——
                var _is_boss = false
                if (variable_instance_exists(_enemy, ""isMiniboss"") && _enemy.isMiniboss)
                    _is_boss = true
                if (!_is_boss && variable_instance_exists(_enemy, ""mob_category1""))
                {
                    var _cat = _enemy.mob_category1
                    if (_cat == ""Boss"" || _cat == ""Cave Boss"")
                        _is_boss = true
                }
                if (!_is_boss && variable_instance_exists(_enemy, ""gain_xp"") && _enemy.gain_xp >= 150)
                    _is_boss = true

                var _tier = 1
                if (variable_instance_exists(_enemy, ""Tier""))
                {
                    var _t = variable_instance_get(_enemy, ""Tier"")
                    if (is_real(_t)) _tier = max(1, _t)
                    else if (is_string(_t) && string_length(string_digits(_t)) > 0) _tier = max(1, real(string_digits(_t)))
                }

                var _is_summoned = object_is_ancestor(_enemy.object_index, o_summoned_entity)

                var _contract_fn = asset_get_index(""scr_bounty_revamp_carried_contract"")
                var _contract = _contract_fn == -1 ? noone : script_execute(_contract_fn)
                var _shop_ensure_fn = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (instance_exists(_contract) && _shop_ensure_fn != -1)
                    script_execute(_shop_ensure_fn, _contract)
                var _qualifies_fn = asset_get_index(""scr_bounty_revamp_kill_qualifies"")
                if (_qualifies_fn != -1 && !script_execute(_qualifies_fn, _contract, _is_summoned))
                    return;

                if (_has_shop)
                {
                    var _shop_points_fn = asset_get_index(""scr_bounty_shop_add_kill_points"")
                    if (_shop_points_fn != -1)
                        script_execute(_shop_points_fn, _tier, _is_boss)
                    var _commission_fn = asset_get_index(""scr_bounty_revamp_commission_on_kill"")
                    var _commission_boss_fn = asset_get_index(""scr_bounty_revamp_is_commission_boss"")
                    if (_commission_fn != -1 && _commission_boss_fn != -1 && instance_exists(_contract))
                        script_execute(_commission_fn, _contract, _enemy, _tier,
                            script_execute(_commission_boss_fn, _enemy))
                }

                if (!_has_bag) return;

                var _faction_bonus = 0
                if (variable_instance_exists(_enemy, ""faction_key""))
                {
                    var _faction = _enemy.faction_key
                    if (_faction == ""Brigand"" || _faction == ""Proselyte"" || _faction == ""Vampire"")
                        _faction_bonus = irandom(3)
                }

                // 多钱袋分润：每个钱袋独立掷骰、独立提示装满。
                var _bp_ensure_fn = asset_get_index(""scr_bounty_pouch_item_ensure"")
                var _bp_mark_full_fn = asset_get_index(""scr_bounty_pouch_mark_full"")
                var _bp_random_fn = asset_get_index(""scr_bounty_pouch_random_reward"")
                var _bp_basket_chance_fn = asset_get_index(""scr_bounty_basket_get_drop_chance"")
                var _bp_basket_chance = _bp_basket_chance_fn == -1
                    ? scr_bounty_get_chance(0.06) : script_execute(_bp_basket_chance_fn)
                var _difficulty_multiplier = scr_bounty_get_difficulty_multiplier()
                var _gold_chance = scr_bounty_get_chance(0.8)
                var _special_chance = scr_bounty_get_chance(0.2)
                var _full_notice_fn = asset_get_index(""scr_bounty_revamp_allow_full_notice"")
                with (o_inv_slot)
                {
                    if ((object_index == _bounty_obj || object_index == _basket_obj)
                        && variable_instance_exists(id, ""owner"") && instance_exists(owner)
                        && owner.object_index == o_inventory
                        && variable_instance_exists(id, ""slotDestroyed"") && !slotDestroyed)
                    {
                        var _g
                        if (_is_boss)
                            _g = 5 + (_tier * 5) + irandom((_tier * 45) - 5) + _faction_bonus
                        else
                            _g = 1 + (_tier * (irandom(_tier) + 1)) + irandom(_tier + 2) + _faction_bonus
                        _g = round(max(_g, 1))

                        if (_bp_ensure_fn != -1)
                            script_execute(_bp_ensure_fn, id)
                        var _is_bounty_basket = object_index == _basket_obj
                        var _bp_level = ds_map_find_value_ext(data, ""bp_level"", 1)

                        var _drop_gold = false
                        if (_is_bounty_basket)
                        {
                            if (_bp_random_fn != -1 && random(1) < _bp_basket_chance)
                                script_execute(_bp_random_fn, id, _is_boss, _tier)
                        }
                        else if (_bp_level >= 4)
                        {
                            // Standard stays exclusive; Easy permits overlap, Hard permits no reward.
                            var _reward_roll = random(1)
                            _drop_gold = _reward_roll < _gold_chance
                            if (_bp_random_fn != -1 && _reward_roll >= 1 - _special_chance)
                                script_execute(_bp_random_fn, id, _is_boss, _tier)
                        }
                        else if (_bp_level == 3)
                        {
                            var _reward_roll = random(1)
                            _drop_gold = _reward_roll < _gold_chance
                            if (_reward_roll >= 1 - _special_chance)
                            {
                                var _old_coin_obj = asset_get_index(""o_inv_old_coin"")
                                var _ancient_amount = _g
                                var _ancient_left = _ancient_amount
                                if (_old_coin_obj != -1)
                                    _ancient_left = scr_container_add_gold(_ancient_amount, _old_coin_obj, 100)
                                var _ancient_added = _ancient_amount - _ancient_left
                                var _ancient_unlocked = false
                                if (_ancient_left > 0 && _bp_mark_full_fn != -1)
                                    _ancient_unlocked = script_execute(_bp_mark_full_fn, id, true)

                                if (_ancient_added > 0)
                                {
                                    if (global.language == 3)
                                        scr_actionsLogAddMessage(""~y~古币钱袋：~/~ +~lg~"" + string(_ancient_added) + ""~/~ 古代钱币"")
                                    else
                                        scr_actionsLogAddMessage(""~y~Ancient Coin Pouch:~/~ +~lg~"" + string(_ancient_added) + ""~/~ Ancient Coins"")
                                }
                                else if (!_ancient_unlocked
                                    && (_full_notice_fn == -1 || script_execute(_full_notice_fn, id)))
                                {
                                    if (global.language == 3)
                                        scr_actionsLogAddMessage(""~y~古币钱袋：~/~ 没有空间容纳古代钱币，请先移出袋中的金币"")
                                    else
                                        scr_actionsLogAddMessage(""~y~Ancient Coin Pouch:~/~ no room for Ancient Coins; remove the crowns first"")
                                }
                            }
                        }
                        else
                            _drop_gold = true

                        if (_drop_gold)
                        {
                            if (_bp_level == 2)
                                _g *= 2
                            _g = round(_g * _difficulty_multiplier)

                            var _left = scr_container_add_gold(_g)
                            var _add = _g - _left

                            if (_add > 0)
                            {
                                if (global.language == 3)
                                    scr_actionsLogAddMessage(""~y~"" + name + ""：~/~ +~lg~"" + string(_add) + ""~/~ 金币"")
                                else
                                    scr_actionsLogAddMessage(""~y~"" + name + "":~/~ +~lg~"" + string(_add) + ""~/~ crowns"")
                            }

                            // 只有原版入袋函数返回未放入的余额，才确认这个钱袋真的已满。
                            // 这不依赖 stack_limit 数值，兼容修改单格堆叠量的其它 Mod。
                            var _just_unlocked = false
                            if (_left > 0 && _bp_mark_full_fn != -1)
                                _just_unlocked = script_execute(_bp_mark_full_fn, id, true)

                            if (_add <= 0 && !_just_unlocked
                                && (_full_notice_fn == -1 || script_execute(_full_notice_fn, id)))
                            {
                                if (global.language == 3)
                                    scr_actionsLogAddMessage(""~y~"" + name + ""~/~ 已 ~r~装满~/~"")
                                else
                                    scr_actionsLogAddMessage(""~y~"" + name + ""~/~ is ~r~full~/~"")
                            }
                        }
                    }
                }
                var _pity_fn = asset_get_index(""scr_bounty_revamp_blueprint_on_kill"")
                if (_pity_fn != -1 && instance_exists(_contract))
                    script_execute(_pity_fn, _contract)
            }
        ", "scr_bounty_hunt_reward");

        Msl.AddFunction(@"
            function scr_bounty_enemydestroy()
            {
                if (!is_full_destroy) return;
                if (!instance_exists(o_player)) return;

                var _is_player_attacker = is_player(last_attacker);
                if (!_is_player_attacker)
                {
                    if (instance_is(last_attacker, " + ArrowProjectileAsset + @") && is_player(last_attacker.owner))
                        _is_player_attacker = true;
                }

                var _player_did_something = scr_tile_distance(id, " + PlayerAsset + @") <= 20
                    && (ds_map_find_value(Received_Damage_Priority, string(o_player.id)) || _is_player_attacker);
                if (!_player_did_something) return;

                if (asset_get_index(""scr_bounty_hunt_reward"") != -1)
                    script_execute(asset_get_index(""scr_bounty_hunt_reward""), id);
            }
        ", "scr_bounty_enemydestroy");
    }

    // 9) 在 o_enemy_Destroy_0 的 `event_inherited` 后用字节码注入无参 wrapper。
    //    这条路径不依赖 LoadGML 的反编译文本，能规避 MSL 视图与 unt4 转储不一致
    //    导致的 MatchFrom 失败。wrapper 自己判 is_full_destroy / 玩家参与击杀。
    private static void HookEnemyDeathForBountyReward()
    {
        Msl.LoadAssemblyAsString("gml_Object_o_enemy_Destroy_0")
           .MatchBelow("event_inherited", 1)
           .InsertBelow("call.i gml_Script_scr_bounty_enemydestroy(argc=0)\r\npopz.v")
           .Save();
    }

    // 10) 新游戏发放一级赏金钱袋，并按主菜单设置发放赏金契约；旧存档不重复发放。
    //    匹配 gml_Object_o_inventory_Create_0 中的 `is_start_equipment = false`，
    //    在 !global.is_load_game 分支里 add_item。
    private static void InjectStartEquipment()
    {
        Msl.LoadGML("gml_Object_o_inventory_Create_0")
            .MatchFrom("is_start_equipment = false")
            .InsertBelow(@"
                if (!global.is_load_game)
                {
                    scr_inventory_add_item(o_inv_bounty_moneybag)
                    if (global.bounty_contract_enabled)
                        scr_inventory_add_item(asset_get_index(""o_inv_bounty_shop_contract""))
                }
            ")
            .Save();
    }

    // 11) 热键：开启 MOD 菜单中的购买选项后，8+F8 购买钱袋（默认关闭）。
    //    目的：旧存档玩家无法触发开局发放，提供一个补救购入途径；
    //    同时支持持有多个钱袋，由 scr_bounty_hunt_reward 的多钱袋分润逻辑共同生钱。
    //    余额判断与扣款均按原版地区规则使用金币和汇票，再刷新玩家可用金额。
    //
    //    实现要点：
    //    - 热键检测逻辑写成 GML 函数 scr_bounty_pouch_hotkey_check()（Msl.AddFunction 环境，
    //      编译器对语法相对宽松；Object Event 的 LoadGML/ReplaceGML 反而很挑剔）。
    //    - 在 o_player_Step_0 的 `event_inherited` 之后用字节码 LoadAssemblyAsString 注入
    //      `call.i gml_Script_scr_bounty_pouch_hotkey_check(argc=0)\r\npopz.v`，
    //      跟 HookEnemyDeathForBountyReward 同样的稳定路径。
    private static void AddBountyPouchPurchaseHotkey()
    {
        Msl.AddFunction(@"
            function scr_bounty_pouch_hotkey_check()
            {
                if (!instance_exists(o_player)) return;
                if (!keyboard_check_pressed(vk_f8)) return;
                if (!global.bounty_pouch_purchase_enabled) return;
                if (!instance_exists(o_inventory)) return;
                if (instance_exists(o_trade_inventory)) return;

                if (!keyboard_check(ord(""8""))) return;

                scr_gold_count(true)
                if (o_player.all_money < 8888)
                {
                    if (global.language == 3)
                        scr_actionsLogAddMessage(""~r~金币不足~/~：购买赏金钱袋需要 ~y~8888~/~ 金币"")
                    else
                        scr_actionsLogAddMessage(""~r~Not enough crowns~/~: Bounty Pouch costs ~y~8888~/~"")
                    return;
                }

                scr_gold_write_off(8888, undefined, true)
                scr_gold_count()
                scr_inventory_add_item(asset_get_index(""o_inv_bounty_moneybag""), o_inventory.id)
                audio_play_sound(snd_skill_craft, 6, 0)
                if (global.language == 3)
                    scr_actionsLogAddMessage(""花费 ~y~8888~/~ 金币购入一只 ~y~赏金钱袋~/~"")
                else
                    scr_actionsLogAddMessage(""Spent ~y~8888~/~ crowns on a ~y~Bounty Pouch~/~"")
            }
        ", "scr_bounty_pouch_hotkey_check");

        Msl.LoadAssemblyAsString("gml_Object_o_player_Step_0")
           .MatchBelow("event_inherited", 1)
           .InsertBelow("call.i gml_Script_scr_bounty_pouch_hotkey_check(argc=0)\r\npopz.v")
           .Save();
    }
}
