using ModShardLauncher;

namespace BountyContractRevamp;

public partial class BountyContractRevamp
{
    private static void AddBountyCommissionFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_is_available()
            {
                var _contract = argument[0]
                if (!instance_exists(_contract)
                    || _contract.object_index != asset_get_index(""o_inv_bounty_shop_contract"")
                    || !variable_instance_exists(_contract, ""data"")
                    || !is_numeric(_contract.data) || !ds_exists(_contract.data, ds_type_map)
                    || ds_map_find_value_ext(_contract.data, ""idName"", """") != ""bounty_shop_contract"")
                    return false
                if (!variable_instance_exists(_contract, ""owner"") || !instance_exists(_contract.owner)
                    || _contract.owner.object_index != o_inventory
                    || variable_instance_get_ext(_contract, ""slotDestroyed"", false)
                    || instance_exists(o_trade_inventory))
                    return false
                return true
            }
        ", "scr_bounty_revamp_commission_is_available");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_generate()
            {
                var _contract = argument[0]
                if (!instance_exists(_contract) || !variable_instance_exists(_contract, ""data"")
                    || !is_numeric(_contract.data) || !ds_exists(_contract.data, ds_type_map))
                    return false
                var _rank_fn = asset_get_index(""scr_bounty_shop_get_rank"")
                var _rank = _rank_fn == -1 ? 0 : script_execute(_rank_fn,
                    ds_map_find_value_ext(_contract.data, ""bounty_shop_points"", 0))
                var _pouch_fn = asset_get_index(""scr_bounty_shop_get_pouch_level"")
                var _pouch_level = _pouch_fn == -1 ? 1 : script_execute(_pouch_fn)
                var _factions = [""Brigand"", ""Proselyte""]
                if (_rank >= 3 || _pouch_level >= 3)
                    array_push(_factions, ""Vampire"")
                ds_map_set(_contract.data, ""bounty_revamp_commission_faction"",
                    _factions[irandom(array_length(_factions) - 1)])
                ds_map_set(_contract.data, ""bounty_revamp_commission_min_tier"",
                    clamp(max(_pouch_level, floor(_rank / 3) + 1), 1, 3))
                ds_map_set(_contract.data, ""bounty_revamp_commission_batch_timestamp"",
                    ds_map_find_value_ext(_contract.data, ""bounty_shop_restock_timestamp"", 0))
                ds_map_set(_contract.data, ""bounty_revamp_commission_state"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_kind"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_progress"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_goal"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_reward"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_schema"", 1)
                return true
            }
        ", "scr_bounty_revamp_commission_generate");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_ensure()
            {
                var _contract = argument[0]
                if (!instance_exists(_contract) || !variable_instance_exists(_contract, ""data"")
                    || !is_numeric(_contract.data) || !ds_exists(_contract.data, ds_type_map)
                    || ds_map_find_value_ext(_contract.data, ""idName"", """") != ""bounty_shop_contract"")
                    return false
                var _generate = asset_get_index(""scr_bounty_revamp_commission_generate"")
                if (_generate == -1)
                    return false
                if (ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_schema"", 0) < 1)
                    return script_execute(_generate, _contract)

                // Active and completed commissions survive every ordinary shop restock.
                if (ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_state"", 0) == 3
                    && ds_map_find_value_ext(_contract.data, ""bounty_shop_restock_timestamp"", 0)
                        > ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_batch_timestamp"", 0))
                    return script_execute(_generate, _contract)
                return true
            }
        ", "scr_bounty_revamp_commission_ensure");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_query()
            {
                var _contract = argument[0]
                var _apply_cancel = asset_get_index(""scr_bounty_revamp_commission_journal_apply_cancel"")
                if (_apply_cancel != -1)
                    script_execute(_apply_cancel, _contract)
                var _ensure = asset_get_index(""scr_bounty_revamp_commission_ensure"")
                if (_ensure == -1 || !script_execute(_ensure, _contract))
                    return -1
                return ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_state"", 0)
            }
        ", "scr_bounty_revamp_commission_query");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_title()
            {
                var _contract = argument[0]
                var _kind = argument[1]
                var _chinese = global.language == 3
                if (_kind == 1)
                {
                    var _faction = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_faction"", ""Brigand"")
                    var _faction_name = _faction
                    if (_chinese)
                    {
                        if (_faction == ""Brigand"")
                            _faction_name = ""匪徒""
                        else if (_faction == ""Proselyte"")
                            _faction_name = ""信徒""
                        else if (_faction == ""Vampire"")
                            _faction_name = ""吸血鬼""
                    }
                    return (_chinese ? ""讨伐"" : ""Hunt "") + _faction_name
                }
                if (_kind == 2)
                {
                    var _tier = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_min_tier"", 1)
                    return _chinese ? ""讨伐"" + string(_tier) + ""阶以上敌人""
                        : ""Hunt Tier "" + string(_tier) + ""+ enemies""
                }
                if (_kind == 3)
                    return _chinese ? ""讨伐首领"" : ""Hunt a boss""
                return """"
            }
        ", "scr_bounty_revamp_commission_title");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_summary()
            {
                var _contract = argument[0]
                var _query = asset_get_index(""scr_bounty_revamp_commission_query"")
                var _title_fn = asset_get_index(""scr_bounty_revamp_commission_title"")
                if (_query == -1 || _title_fn == -1)
                    return """"
                var _state = script_execute(_query, _contract)
                if (_state < 0)
                    return """"
                var _chinese = global.language == 3
                var _prefix = _chinese ? ""~y~商会委托~/~："" : ""~y~Guild Commission~/~: ""
                if (_state == 0)
                    return _prefix + (_chinese ? ""可接取（3选1）"" : ""Available (choose one of three)"")
                if (_state == 3)
                    return _prefix + (_chinese ? ""等待商店下次补货"" : ""Awaiting the next shop restock"")
                var _title = script_execute(_title_fn, _contract,
                    ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_kind"", 0))
                var _progress = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_progress"", 0)
                var _goal = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_goal"", 0)
                var _text = _prefix + _title + "" "" + string(_progress) + ""/"" + string(_goal)
                if (_state == 2)
                    _text += (_chinese ? ""（奖励待领取）"" : "" (reward ready)"")
                return _text
            }
        ", "scr_bounty_revamp_commission_summary");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_base_reward()
            {
                var _contract = argument[0]
                var _kind = argument[1]
                if (!instance_exists(_contract) || !variable_instance_exists(_contract, ""data"")
                    || !is_numeric(_contract.data) || !ds_exists(_contract.data, ds_type_map))
                    return 0
                if (_kind == 1)
                    return 50
                if (_kind == 2)
                    return 75
                if (_kind == 3)
                    return 100
                return 0
            }
        ", "scr_bounty_revamp_commission_base_reward");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_accept()
            {
                var _contract = argument[0]
                var _kind = argument[1]
                var _available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                var _query = asset_get_index(""scr_bounty_revamp_commission_query"")
                var _reward_fn = asset_get_index(""scr_bounty_revamp_commission_base_reward"")
                if (_available == -1 || _query == -1 || _reward_fn == -1 || !script_execute(_available, _contract)
                    || script_execute(_query, _contract) != 0 || _kind < 1 || _kind > 3 || _kind != round(_kind))
                    return false
                var _goals = [8, 10, 1]
                ds_map_set(_contract.data, ""bounty_revamp_commission_kind"", _kind)
                ds_map_set(_contract.data, ""bounty_revamp_commission_goal"", _goals[_kind - 1])
                ds_map_set(_contract.data, ""bounty_revamp_commission_reward"", script_execute(_reward_fn, _contract, _kind))
                ds_map_set(_contract.data, ""bounty_revamp_commission_progress"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_state"", 1)
                var _journal_begin = asset_get_index(""scr_bounty_revamp_commission_journal_begin"")
                if (_journal_begin != -1)
                    script_execute(_journal_begin, _contract)
                var _refresh = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_refresh != -1)
                    script_execute(_refresh, _contract)
                var _title_fn = asset_get_index(""scr_bounty_revamp_commission_title"")
                if (_title_fn != -1)
                {
                    var _title = script_execute(_title_fn, _contract, _kind)
                    scr_actionsLogAddMessage(global.language == 3
                        ? ""~y~赏金委托已接取：~/~"" + _title + ""（"" + string(_goals[_kind - 1]) + ""）""
                        : ""~y~Bounty commission accepted:~/~ "" + _title + "" ("" + string(_goals[_kind - 1]) + "")"")
                }
                return true
            }
        ", "scr_bounty_revamp_commission_accept");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_on_kill()
            {
                var _contract = argument[0]
                var _enemy = argument[1]
                var _tier = argument[2]
                var _is_boss = argument[3]
                var _available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                var _query = asset_get_index(""scr_bounty_revamp_commission_query"")
                if (_available == -1 || _query == -1 || !instance_exists(_enemy)
                    || !script_execute(_available, _contract) || script_execute(_query, _contract) != 1)
                    return false
                var _kind = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_kind"", 0)
                var _matches = false
                if (_kind == 1)
                    _matches = variable_instance_get_ext(_enemy, ""faction_key"", """")
                        == ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_faction"", ""Brigand"")
                else if (_kind == 2)
                    _matches = _tier >= ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_min_tier"", 1)
                else if (_kind == 3)
                    _matches = _is_boss
                if (!_matches)
                    return false
                var _goal = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_goal"", 1)
                var _progress = min(_goal,
                    ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_progress"", 0) + 1)
                ds_map_set(_contract.data, ""bounty_revamp_commission_progress"", _progress)
                if (_progress >= _goal)
                {
                    ds_map_set(_contract.data, ""bounty_revamp_commission_state"", 2)
                    scr_actionsLogAddMessage(global.language == 3
                        ? ""~y~赏金委托完成：~/~契约上的奖励已可领取""
                        : ""~y~Bounty commission completed:~/~ the contract reward is ready to claim"")
                }
                var _journal_sync = asset_get_index(""scr_bounty_revamp_commission_journal_sync"")
                if (_journal_sync != -1)
                    script_execute(_journal_sync, _contract)
                var _refresh = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_refresh != -1)
                    script_execute(_refresh, _contract)
                return true
            }
        ", "scr_bounty_revamp_commission_on_kill");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_claim()
            {
                var _contract = argument[0]
                var _available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                var _query = asset_get_index(""scr_bounty_revamp_commission_query"")
                if (_available == -1 || _query == -1 || !script_execute(_available, _contract)
                    || script_execute(_query, _contract) != 2)
                    return false
                var _difficulty = asset_get_index(""scr_bounty_get_difficulty_multiplier"")
                var _multiplier = _difficulty == -1 ? 1 : script_execute(_difficulty)
                var _reward = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_reward"", 0) * _multiplier
                var _before = clamp(ds_map_find_value_ext(_contract.data, ""bounty_shop_points"", 0), 0, 10000)
                var _after = min(10000, _before + _reward)

                // Record the current stock generation before any tooltip refresh can run.
                ds_map_set(_contract.data, ""bounty_revamp_commission_state"", 3)
                ds_map_set(_contract.data, ""bounty_revamp_commission_batch_timestamp"",
                    ds_map_find_value_ext(_contract.data, ""bounty_shop_restock_timestamp"", 0))
                ds_map_set(_contract.data, ""bounty_shop_points"", _after)
                ds_map_set(_contract.data, ""bounty_revamp_commission_reward"", 0)
                var _journal_sync = asset_get_index(""scr_bounty_revamp_commission_journal_sync"")
                if (_journal_sync != -1)
                    script_execute(_journal_sync, _contract)
                var _rank_up = asset_get_index(""scr_bounty_revamp_rank_up"")
                if (_rank_up != -1)
                    script_execute(_rank_up, _contract, _before, _after)
                var _ensure = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_ensure != -1)
                    script_execute(_ensure, _contract)
                scr_actionsLogAddMessage(global.language == 3
                    ? ""~y~赏金委托奖励：~/~赏金点数 +"" + string(_after - _before)
                    : ""~y~Bounty commission reward:~/~ Bounty Points +"" + string(_after - _before))
                return true
            }
        ", "scr_bounty_revamp_commission_claim");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_abandon()
            {
                var _contract = argument[0]
                var _available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                var _query = asset_get_index(""scr_bounty_revamp_commission_query"")
                if (_available == -1 || _query == -1 || !script_execute(_available, _contract)
                    || script_execute(_query, _contract) != 1)
                    return false
                ds_map_set(_contract.data, ""bounty_revamp_commission_state"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_kind"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_progress"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_goal"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_reward"", 0)
                var _journal_sync = asset_get_index(""scr_bounty_revamp_commission_journal_sync"")
                if (_journal_sync != -1)
                    script_execute(_journal_sync, _contract)
                var _refresh = asset_get_index(""scr_bounty_shop_item_ensure"")
                if (_refresh != -1)
                    script_execute(_refresh, _contract)
                scr_actionsLogAddMessage(global.language == 3
                    ? ""~y~赏金委托已放弃：~/~本批候选仍可接取""
                    : ""~y~Bounty commission abandoned:~/~ the same offers remain available"")
                return true
            }
        ", "scr_bounty_revamp_commission_abandon");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_add_menu()
            {
                var _contract = argument[0]
                var _names = argument[1]
                var _descriptions = argument[2]
                var _available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                var _query = asset_get_index(""scr_bounty_revamp_commission_query"")
                if (_available == -1 || _query == -1
                    || !script_execute(_available, _contract))
                    return false
                var _state = script_execute(_query, _contract)
                var _chinese = global.language == 3
                if (_state >= 0)
                {
                    ds_list_add(_names, ""BountyRevamp_CommissionDialogue"",
                        _chinese ? ""商会委托"" : ""Guild commissions"")
                    ds_list_add(_descriptions, 1, 0)
                }
                return _state >= 0
            }
        ", "scr_bounty_revamp_commission_add_menu");
    }

    private static void InjectBountyCommissionContextMenu()
    {
        Msl.LoadGML("gml_GlobalScript_scr_create_context_menu")
            .MatchFrom("if (_size == 0)")
            .InsertAbove(@"
                var _commission_menu = asset_get_index(""scr_bounty_revamp_commission_add_menu"")
                if (_commission_menu != -1 && instance_exists(interact_id))
                {
                    script_execute(_commission_menu, interact_id, context_name, context_desc)
                    _size = ds_list_size(context_name)
                }
            ")
            .Save();

        Msl.LoadGML("gml_Object_o_context_button_Mouse_4")
            .MatchFrom("case \"Repair\":")
            .InsertAbove(@"
        case ""BountyRevamp_CommissionDialogue"":
            var _commission_dialogue = asset_get_index(""scr_bounty_revamp_commission_dialogue_open"");
            if (_commission_dialogue != -1)
                script_execute(_commission_dialogue, interact_id);
            break;
            ")
            .Save();
    }
}
