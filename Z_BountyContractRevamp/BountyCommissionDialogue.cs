using ModShardLauncher;
using UndertaleModLib;
using UndertaleModLib.Models;

namespace BountyContractRevamp;

public partial class BountyContractRevamp
{
    private static void AddBountyCommissionDialogueFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_contract()
            {
                if (!variable_global_exists(""dialogue_current"")
                    || !is_struct(global.dialogue_current)
                    || !variable_struct_exists(global.dialogue_current, ""RootFragment"")
                    || global.dialogue_current.RootFragment != ""bounty_revamp_guild_commissions""
                    || !variable_struct_exists(global.dialogue_current, ""Variables"")
                    || !is_struct(global.dialogue_current.Variables))
                    return noone
                var _contract = variable_struct_get(global.dialogue_current.Variables, ""bounty_contract"")
                var _available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                if (_available == -1 || !is_numeric(_contract) || !instance_exists(_contract)
                    || !script_execute(_available, _contract))
                    return noone
                return _contract
            }
        ", "scr_bounty_revamp_commission_dialogue_contract");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_action()
            {
                var _action = argument[0]
                var _kind = argument_count > 1 ? argument[1] : 0
                var _contract = scr_bounty_revamp_commission_dialogue_contract()
                if (!instance_exists(_contract) || !instance_exists(o_player)
                    || variable_instance_get_ext(o_player, ""in_battle"", 0) > 0
                    || instance_exists(o_trade_inventory) || instance_exists(o_stash_inventory)
                    || instance_exists(o_ingame_menu_button) || instance_exists(o_craftingMenu))
                {
                    scr_actionsLogAddMessage(global.language == 3
                        ? ""~y~赏金商会：~/~请随身携带契约，待安全时再来。""
                        : ""~y~Bounty Guild:~/~ carry the contract and return when it is safe."")
                    return 0
                }
                var _script = asset_get_index(_action)
                if (_script == -1)
                    return 0
                if (_action == ""scr_bounty_revamp_commission_accept"")
                    return script_execute(_script, _contract, _kind) ? 1 : 0
                if (_action == ""scr_bounty_revamp_commission_claim""
                    || _action == ""scr_bounty_revamp_commission_abandon"")
                    return script_execute(_script, _contract) ? 1 : 0
                return 0
            }
        ", "scr_bounty_revamp_commission_dialogue_action");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_accept1()
            {
                return scr_bounty_revamp_commission_dialogue_action(""scr_bounty_revamp_commission_accept"", 1)
            }
        ", "scr_bounty_revamp_commission_dialogue_accept1");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_accept2()
            {
                return scr_bounty_revamp_commission_dialogue_action(""scr_bounty_revamp_commission_accept"", 2)
            }
        ", "scr_bounty_revamp_commission_dialogue_accept2");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_accept3()
            {
                return scr_bounty_revamp_commission_dialogue_action(""scr_bounty_revamp_commission_accept"", 3)
            }
        ", "scr_bounty_revamp_commission_dialogue_accept3");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_claim()
            {
                return scr_bounty_revamp_commission_dialogue_action(""scr_bounty_revamp_commission_claim"")
            }
        ", "scr_bounty_revamp_commission_dialogue_claim");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_abandon()
            {
                return scr_bounty_revamp_commission_dialogue_action(""scr_bounty_revamp_commission_abandon"")
            }
        ", "scr_bounty_revamp_commission_dialogue_abandon");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_context()
            {
                var _variables = argument[0]
                if (!is_struct(_variables))
                    return undefined
                var _contract = variable_struct_get(_variables, ""bounty_contract"")
                var _available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                var _query = asset_get_index(""scr_bounty_revamp_commission_query"")
                var _title_fn = asset_get_index(""scr_bounty_revamp_commission_title"")
                var _reward_fn = asset_get_index(""scr_bounty_revamp_commission_base_reward"")
                if (_available == -1 || _query == -1 || _title_fn == -1 || _reward_fn == -1
                    || !instance_exists(o_player) || !is_numeric(_contract) || !instance_exists(_contract)
                    || !script_execute(_available, _contract))
                    return undefined
                var _state = script_execute(_query, _contract)
                if (_state < 0 || _state > 3)
                    return undefined
                var _chinese = global.language == 3
                var _root = ""bounty_revamp_guild_commissions""
                // Avoid synthesized struct constructors in the mod compiler.
                var _fragments = json_parse(""{}"")
                var _scripts = json_parse(""{}"")
                var _specs = json_parse(""{}"")
                var _speakers = json_parse(""{}"")
                var _strings = json_parse(""{}"")
                var _context = json_parse(""{}"")
                variable_struct_set(_context, ""Fragments"", _fragments)
                variable_struct_set(_context, ""Scripts"", _scripts)
                variable_struct_set(_context, ""Specs"", _specs)
                variable_struct_set(_context, ""Monologue"", false)
                variable_struct_set(_context, ""RootFragment"", _root)
                variable_struct_set(_context, ""Sounds"", json_parse(""{}""))
                variable_struct_set(_context, ""Variables"", _variables)
                variable_struct_set(_context, ""Speakers"", _speakers)
                variable_struct_set(_context, ""Strings"", _strings)
                variable_struct_set(_context, ""owner"", o_player)
                variable_struct_set(_context, ""__sex"", undefined)
                variable_struct_set(_context, ""__occupation"", undefined)
                variable_struct_set(_context, ""__town"", undefined)
                variable_struct_set(_context, ""__npc_name"", ""Bounty Guild"")
                variable_struct_set(_context, ""__faction_id"", ""BountyGuild"")
                var _action_spec = json_parse(""{}"")
                variable_struct_set(_action_spec, ""action"", true)
                var _generic_spec = json_parse(""{}"")
                variable_struct_set(_generic_spec, ""generic"", true)
                var _main = ""bounty_revamp_commission_main""
                var _leave = ""bounty_revamp_commission_leave_pc""
                var _back = ""bounty_revamp_commission_back_pc""
                var _denied = ""bounty_revamp_commission_denied""
                var _accepted = ""bounty_revamp_commission_accepted""
                var _claimed = ""bounty_revamp_commission_claimed""
                var _abandoned = ""bounty_revamp_commission_abandoned""
                variable_struct_set(_fragments, _root, _main)
                variable_struct_set(_fragments, _leave, ""@dialogue_end"")
                variable_struct_set(_strings, _leave, _chinese ? ""告辞。"" : ""Farewell."")
                variable_struct_set(_speakers, _leave, ""Player"")
                variable_struct_set(_fragments, _back, _main)
                variable_struct_set(_strings, _back, _chinese ? ""我再考虑一下。"" : ""Let me think about it."")
                variable_struct_set(_speakers, _back, ""Player"")
                var _result_nodes = [_denied, _accepted, _claimed, _abandoned]
                var _result_lines = _chinese ? [
                    ""这份契约现在无法办理此事。请稍后再来。"",
                    ""委托已经记下。带着契约完成后，再来领取报酬。"",
                    ""报酬已经记入契约。下次补货时，会有新的委托。"",
                    ""这份委托撤下了。你可以再选一份。""
                ] : [
                    ""This contract cannot process that request now. Please return later."",
                    ""Your commission is recorded. Carry the contract, then return for your reward."",
                    ""Your reward has been credited to the contract. New commissions arrive with the next restock."",
                    ""The commission is withdrawn. You may choose another.""
                ]
                for (var _i = 0; _i < array_length(_result_nodes); _i++)
                {
                    variable_struct_set(_fragments, _result_nodes[_i], [_leave])
                    variable_struct_set(_strings, _result_nodes[_i], _result_lines[_i])
                    variable_struct_set(_speakers, _result_nodes[_i], ""BountyGuild"")
                }

                var _difficulty = asset_get_index(""scr_bounty_get_difficulty_multiplier"")
                var _multiplier = _difficulty == -1 ? 1 : script_execute(_difficulty)
                var _options = []
                if (_state == 0)
                {
                    variable_struct_set(_strings, _main, _chinese
                        ? ""商会收到几份委托。选一份吧。""
                        : ""The guild has a few commissions available. Choose one."")
                    var _goals = [8, 10, 1]
                    for (var _kind = 1; _kind <= 3; _kind++)
                    {
                        var _suffix = string(_kind)
                        var _offer = ""bounty_revamp_commission_offer"" + _suffix + ""_pc""
                        var _details = ""bounty_revamp_commission_details"" + _suffix
                        var _confirm = ""bounty_revamp_commission_accept"" + _suffix + ""_pc""
                        var _action = ""instruction_bounty_revamp_commission_accept"" + _suffix
                        var _title = script_execute(_title_fn, _contract, _kind)
                        var _reward = script_execute(_reward_fn, _contract, _kind) * _multiplier
                        array_push(_options, _offer)
                        variable_struct_set(_fragments, _offer, _details)
                        variable_struct_set(_fragments, _details, [_confirm, _back, _leave])
                        variable_struct_set(_fragments, _confirm, _action)
                        variable_struct_set(_fragments, _action, [_denied, _accepted])
                        variable_struct_set(_strings, _offer, _title + "" "" + string(_goals[_kind - 1]))
                        variable_struct_set(_strings, _details,
                            (_chinese ? ""目标："" : ""Objective: "") + _title + "" "" + string(_goals[_kind - 1])
                            + chr(10) + (_chinese ? ""报酬："" : ""Reward: "") + string(_reward)
                            + (_chinese ? "" 赏金点数。"" : "" Bounty Points."")
                            + chr(10) + (_chinese ? ""接下以后，随身携带契约完成委托。""
                                : ""Carry the contract while completing this commission.""))
                        variable_struct_set(_strings, _confirm, _chinese ? ""这份委托我接了。"" : ""I'll take this commission."")
                        variable_struct_set(_speakers, _offer, ""Player"")
                        variable_struct_set(_speakers, _details, ""BountyGuild"")
                        variable_struct_set(_speakers, _confirm, ""Player"")
                        variable_struct_set(_scripts, _action, ""scr_bounty_revamp_commission_dialogue_accept"" + _suffix)
                        variable_struct_set(_specs, _action, _action_spec)
                    }
                }
                else if (_state == 1 || _state == 2)
                {
                    var _title = script_execute(_title_fn, _contract,
                        ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_kind"", 0))
                    var _progress = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_progress"", 0)
                    var _goal = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_goal"", 0)
                    var _reward = ds_map_find_value_ext(_contract.data, ""bounty_revamp_commission_reward"", 0) * _multiplier
                    variable_struct_set(_strings, _main,
                        _title + "" "" + string(_progress) + ""/"" + string(_goal)
                        + chr(10) + (_chinese ? ""报酬："" : ""Reward: "") + string(_reward)
                        + (_chinese ? "" 赏金点数。"" : "" Bounty Points."")
                        + chr(10) + (_state == 2
                            ? (_chinese ? ""干得不错。来领取报酬吧。"" : ""Well done. Your reward is ready."")
                            : (_chinese ? ""这份委托还没完成。"" : ""This commission is still unfinished."")))
                    if (_state == 2)
                    {
                        var _claim_pc = ""bounty_revamp_commission_claim_pc""
                        var _claim_action = ""instruction_bounty_revamp_commission_claim""
                        array_push(_options, _claim_pc)
                        variable_struct_set(_fragments, _claim_pc, _claim_action)
                        variable_struct_set(_fragments, _claim_action, [_denied, _claimed])
                        variable_struct_set(_strings, _claim_pc, _chinese ? ""领取报酬。"" : ""Claim the reward."")
                        variable_struct_set(_speakers, _claim_pc, ""Player"")
                        variable_struct_set(_scripts, _claim_action, ""scr_bounty_revamp_commission_dialogue_claim"")
                        variable_struct_set(_specs, _claim_action, _action_spec)
                    }
                    else
                    {
                        var _ask_pc = ""bounty_revamp_commission_abandon_ask_pc""
                        var _warn = ""bounty_revamp_commission_abandon_warning""
                        var _abandon_pc = ""bounty_revamp_commission_abandon_pc""
                        var _abandon_action = ""instruction_bounty_revamp_commission_abandon""
                        array_push(_options, _ask_pc)
                        variable_struct_set(_fragments, _ask_pc, _warn)
                        variable_struct_set(_fragments, _warn, [_abandon_pc, _back, _leave])
                        variable_struct_set(_fragments, _abandon_pc, _abandon_action)
                        variable_struct_set(_fragments, _abandon_action, [_denied, _abandoned])
                        variable_struct_set(_strings, _ask_pc, _chinese ? ""我要放弃这份委托。"" : ""I want to abandon this commission."")
                        variable_struct_set(_strings, _warn, _chinese ? ""放弃后，已完成的进度也会作废。确定吗？""
                            : ""Abandoning the commission will discard your progress. Are you sure?"")
                        variable_struct_set(_strings, _abandon_pc, _chinese ? ""确定放弃。"" : ""Abandon it."")
                        variable_struct_set(_speakers, _ask_pc, ""Player"")
                        variable_struct_set(_speakers, _warn, ""BountyGuild"")
                        variable_struct_set(_speakers, _abandon_pc, ""Player"")
                        variable_struct_set(_scripts, _abandon_action, ""scr_bounty_revamp_commission_dialogue_abandon"")
                        variable_struct_set(_specs, _abandon_action, _action_spec)
                    }
                }
                else
                    variable_struct_set(_strings, _main, _chinese ? ""这一批委托已经办完了。等商店下次补货，再来看看。""
                        : ""This batch of commissions is finished. Return after the next shop restock."")

                array_push(_options, _leave)
                variable_struct_set(_fragments, _main, _options)
                variable_struct_set(_speakers, _main, ""BountyGuild"")
                // Fixed generic nodes stay available when repeatable commissions reopen.
                var _keys = variable_struct_get_names(_speakers)
                for (var _i = 0; _i < array_length(_keys); _i++)
                    variable_struct_set(_specs, _keys[_i], _generic_spec)
                variable_struct_set(_specs, _root, _generic_spec)
                return _context
            }
        ", "scr_bounty_revamp_commission_dialogue_context");

        Msl.AddFunction(@"
            function scr_bounty_revamp_commission_dialogue_open()
            {
                var _contract = argument[0]
                var _available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                var _start = asset_get_index(""scr_dialogue_start"")
                if (_available == -1 || _start == -1 || !is_numeric(_contract) || !instance_exists(_contract)
                    || !script_execute(_available, _contract) || !instance_exists(o_player)
                    || instance_exists(o_dialogue) || instance_exists(o_trade_inventory)
                    || instance_exists(o_stash_inventory) || instance_exists(o_ingame_menu_button)
                    || instance_exists(o_craftingMenu)
                    || !variable_global_exists(""__dialogue_flow_data"")
                    || !is_struct(global.__dialogue_flow_data))
                    return false
                if (variable_instance_get_ext(o_player, ""in_battle"", 0) > 0)
                {
                    scr_actionsLogAddMessage(global.language == 3
                        ? ""~y~赏金商会：~/~战斗中无法办理委托。""
                        : ""~y~Bounty Guild:~/~ commissions cannot be handled during combat."")
                    return false
                }
                var _variables = json_parse(""{}"")
                variable_struct_set(_variables, ""bounty_contract"", _contract)
                var _context = scr_bounty_revamp_commission_dialogue_context(_variables)
                if (!is_struct(_context))
                    return false
                variable_struct_set(global.__dialogue_flow_data, _context.RootFragment, _context)
                var _dialog = noone
                // The player owns this remote dialogue; the contract is guarded separately.
                with (o_player)
                    _dialog = script_execute(_start, ""bounty_revamp_guild_commissions"", _variables)
                return is_numeric(_dialog) && instance_exists(_dialog)
            }
        ", "scr_bounty_revamp_commission_dialogue_open");

        Msl.AddFunction(@"
            function scr_bounty_revamp_dialogue_context_create()
            {
                var _root = argument[0]
                var _variables = argument_count > 1 ? argument[1] : undefined
                if (_root != ""bounty_revamp_guild_commissions"")
                    return scr_dialogue_context_create(_root, _variables)
                var _context = scr_bounty_revamp_commission_dialogue_context(_variables)
                if (is_struct(_context))
                    scr_dialogue_context_set(_context)
                return _context
            }
        ", "scr_bounty_revamp_dialogue_context_create");

        Msl.AddFunction(@"
            function scr_bounty_revamp_dialogue_get_avatar()
            {
                var _fragment = argument[0]
                var _speaker_instance = argument_count > 1 ? argument[1] : noone
                if (variable_global_exists(""dialogue_current"") && is_struct(global.dialogue_current)
                    && variable_struct_exists(global.dialogue_current, ""RootFragment"")
                    && global.dialogue_current.RootFragment == ""bounty_revamp_guild_commissions""
                    && dialogue_get_speaker(_fragment) == ""BountyGuild"")
                    return [asset_get_index(""s_bounty_shop_avatar""), global.language == 3 ? ""赏金商会"" : ""Bounty Guild""]
                return dialogue_get_avatar(_fragment, _speaker_instance)
            }
        ", "scr_bounty_revamp_dialogue_get_avatar");
    }

    private static void PatchBountyCommissionDialogue()
    {
        RedirectBountyDialogueCall("gml_GlobalScript_scr_dialogue_start",
            "scr_dialogue_context_create", "scr_bounty_revamp_dialogue_context_create");
        RedirectBountyDialogueCall("gml_GlobalScript_DialogueFlow",
            "dialogue_get_avatar", "scr_bounty_revamp_dialogue_get_avatar");

        Msl.LoadGML("gml_Object_o_dialogue_Step_0")
            .MatchFrom("dialogue_context_set")
            .InsertAbove(@"
                if (is_struct(dialog_id) && variable_struct_exists(dialog_id, ""RootFragment"")
                    && dialog_id.RootFragment == ""bounty_revamp_guild_commissions"")
                {
                    var _bounty_contract = variable_struct_exists(dialog_id, ""Variables"") && is_struct(dialog_id.Variables)
                        ? variable_struct_get(dialog_id.Variables, ""bounty_contract"") : noone
                    var _bounty_available = asset_get_index(""scr_bounty_revamp_commission_is_available"")
                    if (_bounty_available == -1 || !is_numeric(_bounty_contract) || !instance_exists(_bounty_contract)
                        || !script_execute(_bounty_available, _bounty_contract)
                        || !instance_exists(o_player)
                        || variable_instance_get_ext(o_player, ""in_battle"", 0) > 0)
                    {
                        scr_actionsLogAddMessage(global.language == 3
                            ? ""~y~赏金商会：~/~委托办理已中断，请检查随身契约。""
                            : ""~y~Bounty Guild:~/~ the conversation was interrupted; check your carried contract."")
                        dialogue_ended = true
                        instance_destroy()
                        exit
                    }
                }
            ")
            .Save();
    }

    private static void RedirectBountyDialogueCall(string codeName, string originalName, string wrapperName)
    {
        UndertaleCode code = DataLoader.data.Code.ByName(codeName)
            ?? throw new InvalidOperationException($"Bounty dialogue hook: missing native code {codeName}.");
        UndertaleFunction wrapper = DataLoader.data.Functions.ByName($"gml_Script_{wrapperName}")
            ?? DataLoader.data.Functions.ByName(wrapperName)
            ?? throw new InvalidOperationException($"Bounty dialogue hook: missing registered function {wrapperName}.");
        UndertaleInstruction[] calls = code.Instructions.Where(instruction =>
            instruction.Kind == UndertaleInstruction.Opcode.Call
            && (instruction.Function?.Target?.Name.Content == originalName
                || instruction.Function?.Target?.Name.Content == $"gml_Script_{originalName}")).ToArray();
        if (calls.Length != 1 || calls[0].ArgumentsCount != 2)
        {
            string counts = string.Join(", ", calls.Select(call => call.ArgumentsCount));
            throw new InvalidOperationException($"Bounty dialogue hook: expected one {originalName} call with two arguments in {codeName}; found {calls.Length} calls with argument counts [{counts}].");
        }

        // Replace only the reference; native instruction addresses and child offsets stay intact.
        calls[0].Function = new UndertaleInstruction.Reference<UndertaleFunction>(wrapper);
    }
}
