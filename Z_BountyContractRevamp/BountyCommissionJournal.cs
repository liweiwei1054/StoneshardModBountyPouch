using ModShardLauncher;
using UndertaleModLib.Models;

namespace BountyContractRevamp;

public partial class BountyContractRevamp
{
    private static void AddBountyCommissionJournalFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_valid_contract()
            {
                var _contract = argument[0]
                return instance_exists(_contract)
                    && _contract.object_index == asset_get_index(""o_inv_bounty_shop_contract"")
                    && variable_instance_exists(_contract, ""data"")
                    && is_numeric(_contract.data) && ds_exists(_contract.data, ds_type_map)
                    && ds_map_find_value_ext(_contract.data, ""idName"", """") == ""bounty_shop_contract""
            }
        ", "scr_bounty_revamp_commission_journal_valid_contract");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_ensure()
            {
                if (!variable_global_exists(""characterDataMap"")
                    || !is_numeric(global.characterDataMap) || !ds_exists(global.characterDataMap, ds_type_map)
                    || !variable_global_exists(""questsDataMap"")
                    || !is_numeric(global.questsDataMap) || !ds_exists(global.questsDataMap, ds_type_map)
                    || !variable_global_exists(""journalDataMap"")
                    || !is_numeric(global.journalDataMap) || !ds_exists(global.journalDataMap, ds_type_map))
                    return false
                var _lists = [""questsList"", ""tasksCompletedList"", ""tasksFailedList""]
                for (var _i = 0; _i < array_length(_lists); _i++)
                {
                    var _list = ds_map_find_value_ext(global.journalDataMap, _lists[_i], -4)
                    if (!is_numeric(_list) || !ds_exists(_list, ds_type_list))
                        return false
                }
                if (!ds_map_exists(global.questsDataMap, ""bounty_revamp_commission""))
                    scr_quest_init(""bounty_revamp_commission"", ""bounty_revamp_commission_description"", [
                        ""bounty_revamp_commission_objective"", 8, ""bounty_revamp_commission_description"", [],
                        ""bounty_revamp_commission_return"", 1, ""bounty_revamp_commission_description"", []])
                var _quest = ds_map_find_value_ext(global.questsDataMap, ""bounty_revamp_commission"", -4)
                if (!is_numeric(_quest) || !ds_exists(_quest, ds_type_map))
                    return false
                var _tasks = ds_map_find_value_ext(_quest, ""Tasks"", -4)
                return is_numeric(_tasks) && ds_exists(_tasks, ds_type_list) && ds_list_size(_tasks) >= 10
            }
        ", "scr_bounty_revamp_commission_journal_ensure");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_reset()
            {
                if (!scr_bounty_revamp_commission_journal_ensure())
                    return false
                var _quest = ds_map_find_value(global.questsDataMap, ""bounty_revamp_commission"")
                var _tasks = ds_map_find_value(_quest, ""Tasks"")
                // The diary and open journal retain this map: reset its fields in place.
                ds_map_set(_quest, ""CurrentTask"", ""N/A"")
                ds_map_set(_quest, ""CurrentDescription"", ""N/A"")
                ds_map_set(_quest, ""IsStarted"", false)
                ds_map_set(_quest, ""isComplete"", 0)
                ds_map_set(_quest, ""currentTimestamp"", -4)
                ds_map_set(_quest, ""StartedAtTimestamp"", -4)
                ds_map_set(_quest, ""CompletedAtTimestamp"", -4)
                ds_list_replace(_tasks, 2, -1)
                ds_list_replace(_tasks, 7, -1)
                var _lists = [""questsList"", ""tasksCompletedList"", ""tasksFailedList""]
                for (var _i = 0; _i < array_length(_lists); _i++)
                    scr_journalTaskDelete(ds_map_find_value(global.journalDataMap, _lists[_i]), ""bounty_revamp_commission"")
                ds_map_set(global.characterDataMap, ""bounty_revamp_journal_render_stamp"", """")
                with (o_diary)
                {
                    if (map == _quest)
                    {
                        alarm[0] = -1
                        if (!hasNext || mapNext == _quest)
                        {
                            mapNext = -4
                            questNext = false
                            newestNext = false
                        }
                        event_perform(ev_alarm, 0)
                    }
                    else if (mapNext == _quest)
                    {
                        // A queued update may already be fading out the current task.
                        alarm[0] = -1
                        if (map != -4)
                        {
                            mapNext = map
                            questNext = quest
                            newestNext = newest
                            event_perform(ev_alarm, 0)
                        }
                        else
                        {
                            mapNext = -4
                            questNext = false
                            newestNext = false
                            hasNext = false
                        }
                    }
                }
                if (ds_map_find_value_ext(global.journalDataMap, ""diaryQuest"", false)
                    && ds_map_find_value_ext(global.journalDataMap, ""diaryTask"", """") == ""bounty_revamp_commission"")
                {
                    ds_map_set(global.journalDataMap, ""diaryTask"", -4)
                    ds_map_set(global.journalDataMap, ""diaryQuest"", false)
                }
                return true
            }
        ", "scr_bounty_revamp_commission_journal_reset");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_apply_cancel()
            {
                var _contract = argument[0]
                if (!scr_bounty_revamp_commission_journal_valid_contract(_contract)
                    || !variable_global_exists(""characterDataMap"")
                    || !is_numeric(global.characterDataMap) || !ds_exists(global.characterDataMap, ds_type_map))
                    return false
                var _round = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_round"", 0)
                var _cancelled = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_cancelled_round"", 0)
                if (_round <= 0 || _round != _cancelled)
                    return false
                ds_map_set(_contract.data, ""bounty_revamp_commission_state"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_kind"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_progress"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_goal"", 0)
                ds_map_set(_contract.data, ""bounty_revamp_commission_reward"", 0)
                return true
            }
        ", "scr_bounty_revamp_commission_journal_apply_cancel");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_begin()
            {
                var _contract = argument[0]
                if (!scr_bounty_revamp_commission_journal_valid_contract(_contract)
                    || !scr_bounty_revamp_commission_journal_ensure())
                    return false
                var _round = max(ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_serial"", 0),
                    ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_round"", 0)) + 1
                ds_map_set(global.characterDataMap, ""bounty_revamp_journal_serial"", _round)
                ds_map_set(global.characterDataMap, ""bounty_revamp_journal_round"", _round)
                ds_map_set(_contract.data, ""bounty_revamp_commission_round"", _round)
                scr_bounty_revamp_commission_journal_reset()
                var _sync = asset_get_index(""scr_bounty_revamp_commission_journal_sync"")
                return _sync != -1 && script_execute(_sync, _contract)
            }
        ", "scr_bounty_revamp_commission_journal_begin");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_text()
            {
                if (!variable_global_exists(""characterDataMap"")
                    || !is_numeric(global.characterDataMap) || !ds_exists(global.characterDataMap, ds_type_map)
                    || !variable_global_exists(""quest_text"")
                    || !is_numeric(global.quest_text) || !ds_exists(global.quest_text, ds_type_map))
                    return false
                var _chinese = global.language == 3
                var _kind = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_kind"", 0)
                var _goal = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_goal"", 1)
                var _state = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_state"", 0)
                var _paused = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_paused"", false)
                var _objective = _chinese ? ""完成商会的讨伐委托"" : ""Complete the guild's hunting commission""
                if (_kind == 1)
                {
                    var _faction = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_faction"", ""Brigand"")
                    var _name = _faction
                    if (_chinese)
                    {
                        if (_faction == ""Brigand"") _name = ""匪徒""
                        else if (_faction == ""Proselyte"") _name = ""信徒""
                        else if (_faction == ""Vampire"") _name = ""吸血鬼""
                    }
                    _objective = (_chinese ? ""讨伐"" : ""Defeat "") + _name
                }
                else if (_kind == 2)
                {
                    var _tier = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_min_tier"", 1)
                    _objective = _chinese ? ""讨伐"" + string(_tier) + ""阶以上敌人""
                        : ""Defeat Tier "" + string(_tier) + ""+ enemies""
                }
                else if (_kind == 3)
                    _objective = _chinese ? ""讨伐一名首领"" : ""Defeat a boss""
                var _description = _chinese ? ""赏金商会发来了一份讨伐委托。"" : ""The Bounty Guild has issued a hunting commission.""
                var _reward = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_reward"", 0)
                if (_reward > 0)
                    _description += chr(10) + (_chinese ? ""报酬："" : ""Reward: "") + string(_reward)
                        + (_chinese ? ""赏金点数。"" : "" Bounty Points."")
                if (_state == 3)
                    _description += chr(10) + (_chinese ? ""商会已确认战果，报酬已经结清。""
                        : ""The guild has confirmed the result and paid the reward."")
                else if (_paused)
                    _description += chr(10) + (_chinese ? ""契约未随身携带，委托暂缓。取回契约后可继续。""
                        : ""The contract is not being carried. This commission is paused until it is recovered."")
                else if (_state == 2)
                    _description += chr(10) + (_chinese ? ""讨伐已完成，可通过契约向商会交付。""
                        : ""The hunt is complete. Contact the guild through the contract to claim the reward."")
                else
                    _description += chr(10) + (_chinese ? ""随身携带契约，完成讨伐后向商会交付。""
                        : ""Carry the contract during the hunt, then report back to the guild."")
                ds_map_set(global.quest_text, ""bounty_revamp_commission"", _chinese ? ""商会委托"" : ""Guild Commission"")
                ds_map_set(global.quest_text, ""bounty_revamp_commission_description"", _description)
                ds_map_set(global.quest_text, ""bounty_revamp_commission_objective"", _objective)
                ds_map_set(global.quest_text, ""bounty_revamp_commission_return"", _paused
                    ? (_chinese ? ""取回赏金契约"" : ""Recover the Bounty Contract"")
                    : (_chinese ? ""通过契约向赏金商会交付"" : ""Report to the Bounty Guild through the contract""))
                return true
            }
        ", "scr_bounty_revamp_commission_journal_text");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_render()
            {
                if (!scr_bounty_revamp_commission_journal_ensure())
                    return false
                var _state = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_state"", 0)
                if (_state < 1 || _state > 3)
                    return false
                scr_bounty_revamp_commission_journal_text()
                var _quest = ds_map_find_value(global.questsDataMap, ""bounty_revamp_commission"")
                var _round = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_round"", 0)
                var _progress = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_progress"", 0)
                var _goal = max(1, ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_goal"", 1))
                var _paused = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_paused"", false)
                var _stamp = string(_round) + "":"" + string(_state) + "":"" + string(_progress)
                    + "":"" + string(_goal) + "":"" + string(_paused) + "":"" + string(global.language)
                if (ds_map_find_value_ext(_quest, ""bounty_revamp_round"", 0) != _round)
                {
                    scr_bounty_revamp_commission_journal_reset()
                    ds_map_set(_quest, ""bounty_revamp_round"", _round)
                }
                else if (ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_render_stamp"", """") == _stamp
                    && ds_map_find_value_ext(_quest, ""IsStarted"", false))
                    return true
                var _tasks = ds_map_find_value(_quest, ""Tasks"")
                ds_list_replace(_tasks, 1, _goal)
                scr_quest_set_progress(""bounty_revamp_commission"", ""bounty_revamp_commission_objective"", clamp(_progress, 0, _goal))
                scr_quest_set_progress(""bounty_revamp_commission"", ""bounty_revamp_commission_return"",
                    _state == 3 ? 1 : (_state == 2 ? 0 : -1))
                ds_map_set(_quest, ""CurrentTask"", _state >= 2 ? ""bounty_revamp_commission_return"" : ""bounty_revamp_commission_objective"")
                ds_map_set(_quest, ""CurrentDescription"", ""bounty_revamp_commission_description"")
                if (_state == 3 && ds_map_find_value_ext(_quest, ""isComplete"", 0) != 1)
                    scr_quest_set_complete(""bounty_revamp_commission"")
                ds_map_set(global.characterDataMap, ""bounty_revamp_journal_render_stamp"", _stamp)
                scr_dialogue_quest_update_journal(""bounty_revamp_commission"")
                var _journal_refresh = asset_get_index(""scr_bounty_revamp_commission_journal_refresh"")
                if (_journal_refresh != -1)
                    script_execute(_journal_refresh)
                return true
            }
        ", "scr_bounty_revamp_commission_journal_render");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_sync()
            {
                if (!variable_global_exists(""characterDataMap"")
                    || !is_numeric(global.characterDataMap) || !ds_exists(global.characterDataMap, ds_type_map)
                    || !instance_exists(o_player) || !instance_exists(o_inventory))
                    return false
                var _contract = argument_count > 0 ? argument[0] : noone
                var _carried = scr_bounty_revamp_carried_contract()
                // Only a carried contract can update the journal's authoritative snapshot.
                if (!scr_bounty_revamp_commission_journal_valid_contract(_contract) || _contract != _carried)
                    _contract = _carried
                var _old_state = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_state"", 0)
                if (!scr_bounty_revamp_commission_journal_valid_contract(_contract))
                {
                    if (_old_state == 1 || _old_state == 2)
                    {
                        ds_map_set(global.characterDataMap, ""bounty_revamp_journal_paused"", true)
                        return scr_bounty_revamp_commission_journal_render()
                    }
                    if (_old_state == 3)
                        return scr_bounty_revamp_commission_journal_render()
                    return false
                }
                scr_bounty_revamp_commission_journal_apply_cancel(_contract)
                var _state = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_state"", 0)
                var _round = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_round"", 0)
                if (_state == 1 || _state == 2)
                {
                    if (_round <= 0)
                        return scr_bounty_revamp_commission_journal_begin(_contract)
                    var _keys = [""kind"", ""progress"", ""goal"", ""faction"", ""min_tier""]
                    var _defaults = [0, 0, 1, ""Brigand"", 1]
                    for (var _i = 0; _i < array_length(_keys); _i++)
                        ds_map_set(global.characterDataMap, ""bounty_revamp_journal_"" + _keys[_i],
                            ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_"" + _keys[_i], _defaults[_i]))
                    var _difficulty = asset_get_index(""scr_bounty_get_difficulty_multiplier"")
                    var _multiplier = _difficulty == -1 ? 1 : script_execute(_difficulty)
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_reward"",
                        ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_reward"", 0) * _multiplier)
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_round"", _round)
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_state"", _state)
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_paused"", false)
                    return scr_bounty_revamp_commission_journal_render()
                }
                if (_state == 3 && _round > 0
                    && _round == ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_round"", 0)
                    && (_old_state == 1 || _old_state == 2 || _old_state == 3))
                {
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_state"", 3)
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_paused"", false)
                    return scr_bounty_revamp_commission_journal_render()
                }
                if (_state == 0 && (_old_state == 1 || _old_state == 2))
                {
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_cancelled_round"", _round)
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_state"", 4)
                    ds_map_set(global.characterDataMap, ""bounty_revamp_journal_paused"", false)
                    scr_bounty_revamp_commission_journal_reset()
                    var _journal_refresh = asset_get_index(""scr_bounty_revamp_commission_journal_refresh"")
                    if (_journal_refresh != -1)
                        script_execute(_journal_refresh)
                }
                else if (_old_state == 3)
                    return scr_bounty_revamp_commission_journal_render()
                return true
            }
        ", "scr_bounty_revamp_commission_journal_sync");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_abandon()
            {
                if (!variable_global_exists(""characterDataMap"")
                    || !is_numeric(global.characterDataMap) || !ds_exists(global.characterDataMap, ds_type_map))
                    return false
                var _state = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_state"", 0)
                var _round = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_round"", 0)
                if ((_state != 1 && _state != 2) || _round <= 0)
                    return false
                // This saved tombstone also applies when the item is in an unloaded room.
                ds_map_set(global.characterDataMap, ""bounty_revamp_journal_cancelled_round"", _round)
                ds_map_set(global.characterDataMap, ""bounty_revamp_journal_state"", 4)
                ds_map_set(global.characterDataMap, ""bounty_revamp_journal_paused"", false)
                var _contract = scr_bounty_revamp_carried_contract()
                if (scr_bounty_revamp_commission_journal_valid_contract(_contract))
                {
                    scr_bounty_revamp_commission_journal_apply_cancel(_contract)
                    var _refresh = asset_get_index(""scr_bounty_shop_item_ensure"")
                    if (_refresh != -1)
                        script_execute(_refresh, _contract)
                }
                scr_bounty_revamp_commission_journal_reset()
                var _journal_refresh = asset_get_index(""scr_bounty_revamp_commission_journal_refresh"")
                if (_journal_refresh != -1)
                    script_execute(_journal_refresh)
                scr_actionsLogAddMessage(global.language == 3
                    ? ""~y~商会委托已放弃：~/~本次讨伐进度已清除""
                    : ""~y~Guild commission abandoned:~/~ progress for this hunt has been cleared"")
                return true
            }
        ", "scr_bounty_revamp_commission_journal_abandon");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_tick()
            {
                if (!instance_exists(o_player) || !instance_exists(o_inventory))
                    return false
                var _last = variable_instance_get_ext(o_player, ""bounty_revamp_journal_last_tick"", -1000)
                if (current_time >= _last && current_time - _last < 1000)
                    return false
                variable_instance_set(o_player, ""bounty_revamp_journal_last_tick"", current_time)
                return scr_bounty_revamp_commission_journal_sync()
            }
        ", "scr_bounty_revamp_commission_journal_tick");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_refresh()
            {
                with (o_journal)
                {
                    if (variable_instance_get_ext(id, ""active"", false))
                        event_user(3)
                }
            }
        ", "scr_bounty_revamp_commission_journal_refresh");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_journal_button()
            {
                if (!guiVisible || !quest || !is_numeric(map) || !ds_exists(map, ds_type_map)
                    || ds_map_find_value_ext(map, ""Name"", """") != ""bounty_revamp_commission"")
                    return
                if (instance_exists(mapButton))
                    instance_destroy(mapButton)
                mapButton = -4
                mapButtonHeight = 0
                var _state = ds_map_find_value_ext(global.characterDataMap, ""bounty_revamp_journal_state"", 0)
                if ((_state == 1 || _state == 2) && instance_exists(journal))
                {
                    var _button_object = asset_get_index(""o_bounty_revamp_journal_abandon"")
                    if (_button_object != -1)
                    {
                        var _x = drawAreaWidth + journal.rightContainerX
                        var _y = drawAreaHeight + journal.rightContainerY
                        bountyAbandonButton = scr_guiCreateInteractive(journal, _button_object, depth - 1)
                        if (instance_exists(bountyAbandonButton))
                        {
                            var _button = bountyAbandonButton
                            with (_button)
                                scr_guiLayoutOffsetUpdate(id, _x - sprite_width / 2 - other.contentSpaceX,
                                    _y - sprite_height / 2 - other.contentSpaceY)
                            mapButtonHeight = (contentSpaceY + _button.sprite_height) * surfaceScale
                        }
                    }
                }
                contentHeight = titleHeight + infoHeight + lineHeight + descriptionHeight
                    + targetsHeight + rewardsHeight + mapButtonHeight
            }
        ", "scr_bounty_revamp_commission_journal_button");
    }

    private static void InjectBountyCommissionJournal()
    {
        // Reuse a native button appearance; the new object has its own non-debug action.
        string buttonSprite = Msl.GetObject("o_journalQuestDebugFail").Sprite.Name.Content;
        UndertaleGameObject button = Msl.AddObject(
            name: "o_bounty_revamp_journal_abandon",
            parentName: "o_button",
            spriteName: buttonSprite,
            isVisible: true,
            isPersistent: false,
            isAwake: true);
        button.ApplyEvent(new MslEvent(eventType: EventType.Create, subtype: 0, code: @"
            event_inherited()
            text = global.language == 3 ? ""放弃委托"" : ""Abandon""
            drawText = true
            bountyConfirmAbandon = false
        "));
        button.ApplyEvent(new MslEvent(eventType: EventType.Other, subtype: 10, code: @"
            if (!bountyConfirmAbandon)
            {
                bountyConfirmAbandon = true
                text = global.language == 3 ? ""确认放弃"" : ""Confirm""
            }
            else
            {
                var _abandon = asset_get_index(""scr_bounty_revamp_commission_journal_abandon"")
                if (_abandon != -1)
                    script_execute(_abandon)
            }
        "));

        Msl.LoadAssemblyAsString("gml_Object_o_player_Step_0")
            .MatchBelow("event_inherited", 1)
            .InsertBelow("call.i gml_Script_scr_bounty_revamp_commission_journal_tick(argc=0)\r\npopz.v")
            .Save();
        Msl.LoadGML("gml_Object_o_journalTasksRender_Create_0")
            .MatchFrom("mapButton =")
            .InsertBelow("bountyAbandonButton = -4;")
            .Save();
        Msl.LoadGML("gml_Object_o_journalTasksRender_Other_20")
            .MatchFrom("if (mapButton")
            .InsertAbove(@"
                if (instance_exists(bountyAbandonButton))
                    instance_destroy(bountyAbandonButton)
                bountyAbandonButton = -4
            ")
            .Save();
        Msl.LoadGML("gml_Object_o_journalTasksRender_Other_20")
            .MatchFrom("contentHeight = titleHeight")
            .InsertBelow(@"
                var _bounty_journal_button = asset_get_index(""scr_bounty_revamp_commission_journal_button"")
                if (_bounty_journal_button != -1)
                    script_execute(_bounty_journal_button)
            ")
            .Save();
        Msl.LoadGML("gml_Object_o_journalTasksRender_Destroy_0")
            .MatchFrom("event_inherited()")
            .InsertBelow(@"
                if (instance_exists(bountyAbandonButton))
                    instance_destroy(bountyAbandonButton)
                bountyAbandonButton = -4
            ")
            .Save();
    }
}
