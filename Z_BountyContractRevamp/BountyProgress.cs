using ModShardLauncher;

namespace BountyContractRevamp;

public partial class BountyContractRevamp
{
    private static void PatchBountyProgressHover()
    {
        Msl.LoadGML("gml_Object_o_hoverConsum_Other_20")
            .MatchFrom("with (owner)")
            .InsertAbove(@"
                if (instance_exists(owner))
                {
                    var _bounty_refresh = -1
                    var _show_collection = false
                    if (owner.object_index == asset_get_index(""o_inv_bounty_shop_contract"")
                        || owner.object_index == asset_get_index(""o_loot_bounty_shop_contract""))
                    {
                        _bounty_refresh = asset_get_index(""scr_bounty_shop_item_ensure"")
                        _show_collection = true
                    }
                    else if (owner.object_index == asset_get_index(""o_inv_bounty_cache"")
                        || owner.object_index == asset_get_index(""o_loot_bounty_cache""))
                        _bounty_refresh = asset_get_index(""scr_bounty_cache_item_ensure"")
                    else if (owner.object_index == asset_get_index(""o_inv_bounty_moneybag""))
                        _bounty_refresh = asset_get_index(""scr_bounty_pouch_item_ensure"")
                    if (_bounty_refresh != -1)
                    {
                        if (_show_collection)
                            script_execute(_bounty_refresh, owner, true)
                        else
                            script_execute(_bounty_refresh, owner)
                    }
                    scr_bounty_shop_update_special_price(owner)
                }
            ")
            .Save();
    }

    private static void AddBountyProgressFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_revamp_carried_contract()
            {
                var _object = asset_get_index(""o_inv_bounty_shop_contract"")
                var _contract = noone
                with (o_inv_slot)
                {
                    if (_contract == noone && object_index == _object
                        && variable_instance_exists(id, ""owner"") && instance_exists(owner)
                        && owner.object_index == o_inventory
                        && !variable_instance_get_ext(id, ""slotDestroyed"", false)
                        && variable_instance_exists(id, ""data"")
                        && is_numeric(data) && ds_exists(data, ds_type_map))
                        _contract = id
                }
                return _contract
            }
        ", "scr_bounty_revamp_carried_contract");

        Msl.AddFunction(@"
            function scr_bounty_revamp_rank_up()
            {
                var _rank_fn = asset_get_index(""scr_bounty_shop_get_rank"")
                if (_rank_fn == -1 || !instance_exists(argument[0]))
                    return false
                var _before = script_execute(_rank_fn, argument[1])
                var _after = script_execute(_rank_fn, argument[2])
                if (_after <= _before)
                    return false
                var _cn = [""陌生"", ""初识"", ""熟悉"", ""认可"", ""友好"", ""尊敬"", ""崇敬"", ""传奇""]
                var _en = [""Unknown"", ""Acquainted"", ""Familiar"", ""Recognized"",
                    ""Friendly"", ""Respected"", ""Revered"", ""Legendary""]
                scr_actionsLogAddMessage(global.language == 3
                    ? ""~y~商会声望提升：~/~"" + _cn[_after]
                    : ""~y~Guild Standing increased:~/~ "" + _en[_after])
                return true
            }
        ", "scr_bounty_revamp_rank_up");

        Msl.AddFunction(@"
            function scr_bounty_revamp_contract_progress()
            {
                var _contract = argument[0]
                var _points = clamp(ds_map_find_value_ext(_contract.data, ""bounty_shop_points"", 0), 0, 10000)
                var _targets = [500, 1500, 3000, 5000, 7000, 8500, 10000]
                var _text = global.language == 3 ? ""~lg~声望已达最高~/~"" : ""~lg~Maximum standing reached~/~""
                for (var _i = 0; _i < array_length(_targets); _i++)
                {
                    if (_points < _targets[_i])
                    {
                        var _remaining = ceil(_targets[_i] - _points)
                        _text = global.language == 3
                            ? ""下一档声望：还需 "" + string(_remaining) + "" 点（目标 "" + string(_targets[_i]) + ""）""
                            : ""Next standing: "" + string(_remaining) + "" points to "" + string(_targets[_i])
                        break
                    }
                }
                _text += chr(10)
                if (!ds_map_find_value_ext(_contract.data, ""bounty_shop_first_stock_generated"", false))
                    return _text + (global.language == 3 ? ""~y~首批商品待开启~/~"" : ""~y~First stock ready to open~/~"")
                var _timestamp = ds_map_find_value_ext(_contract.data, ""bounty_shop_restock_timestamp"", scr_timeGetTimestamp())
                var _hours = max(0, _contract.Restock_Time - scr_timeGetPassed(_timestamp, 2))
                if (_hours <= 0)
                    return _text + (global.language == 3 ? ""~y~再次打开商店即可补货~/~"" : ""~y~Reopen the shop to restock~/~"")
                return _text + (global.language == 3
                    ? ""~y~补货剩余~/~："" + string(ceil(_hours)) + "" 小时""
                    : ""~y~Restock in~/~: "" + string(ceil(_hours)) + "" hours"")
            }
        ", "scr_bounty_revamp_contract_progress");

        Msl.AddFunction(@"
            function scr_bounty_revamp_kill_qualifies()
            {
                if (!argument[1])
                    return true
                var _contract = argument[0]
                if (!instance_exists(_contract))
                    return false
                var _window = floor(scr_timeGetTimestamp() / 60)
                if (ds_map_find_value_ext(_contract.data, ""bounty_shop_summon_window"", -1) == _window)
                {
                    if (ds_map_find_value_ext(_contract.data, ""bounty_shop_summon_warn_window"", -1) != _window)
                    {
                        ds_map_set(_contract.data, ""bounty_shop_summon_warn_window"", _window)
                        scr_actionsLogAddMessage(global.language == 3
                            ? ""~y~赏金商会：~/~本轮其余召唤类敌人不再提供赏金奖励或委托进度""
                            : ""~y~Bounty Guild:~/~ further summoned enemies in this window grant no bounty or progress"")
                    }
                    return false
                }
                ds_map_set(_contract.data, ""bounty_shop_summon_window"", _window)
                ds_map_set(_contract.data, ""bounty_shop_summon_warn_window"", -1)
                return true
            }
        ", "scr_bounty_revamp_kill_qualifies");

        Msl.AddFunction(@"
            function scr_bounty_revamp_is_commission_boss()
            {
                var _enemy = argument[0]
                if (!instance_exists(_enemy))
                    return false
                if (variable_instance_get_ext(_enemy, ""isBoss"", false)
                    || variable_instance_get_ext(_enemy, ""isMiniboss"", false))
                    return true
                var _category = variable_instance_get_ext(_enemy, ""mob_category1"", """")
                return _category == ""Boss"" || _category == ""Cave Boss""
            }
        ", "scr_bounty_revamp_is_commission_boss");

        Msl.AddFunction(@"
            function scr_bounty_revamp_allow_full_notice()
            {
                var _item = argument[0]
                if (!instance_exists(_item))
                    return false
                var _last = variable_instance_get_ext(_item, ""bounty_full_msg_time"", -100000)
                if (current_time - _last <= 30000)
                    return false
                variable_instance_set(_item, ""bounty_full_msg_time"", current_time)
                return true
            }
        ", "scr_bounty_revamp_allow_full_notice");

        Msl.AddFunction(@"
            function scr_bounty_revamp_upgrade_progress()
            {
                var _item = argument[0]
                var _level = ds_map_find_value_ext(_item.data, ""bp_level"", 1)
                if (_level >= 4)
                    return """"
                var _amount_fn = asset_get_index(""scr_bounty_pouch_get_content_amount"")
                var _currency_fn = asset_get_index(""scr_bounty_pouch_has_only_required_currency"")
                var _amount = _amount_fn == -1 ? 0 : script_execute(_amount_fn, _item)
                var _pure = _currency_fn != -1 && script_execute(_currency_fn, _item)
                var _ready = ds_map_find_value_ext(_item.data, ""bp_upgrade_ready"", false)
                var _chinese = global.language == 3
                var _currency = _level == 3 ? (_chinese ? ""古代钱币"" : ""Ancient Coins"")
                    : (_chinese ? ""金币"" : ""crowns"")
                var _text = _chinese ? ""升级币种："" + _currency : ""Upgrade currency: "" + _currency
                if (_amount > 0 && !_pure)
                    _text += chr(10) + (_chinese ? ""升级前请移出其他币种或物品""
                        : ""Remove other currencies or items before upgrading"")
                _text += chr(10)
                if (_ready && _pure)
                    _text += (_chinese ? ""~lg~已可升级；升级会消耗袋内钱币~/~"" : ""~lg~Ready; upgrading consumes the currency~/~"")
                else
                    _text += (_chinese ? ""仅用该币种装满后击杀确认；升级会消耗钱币""
                        : ""Fill with this currency, then defeat an enemy; upgrading consumes it"")
                return _text
            }
        ", "scr_bounty_revamp_upgrade_progress");
    }
}
