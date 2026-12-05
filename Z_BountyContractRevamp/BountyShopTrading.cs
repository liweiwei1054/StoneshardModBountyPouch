using ModShardLauncher;

namespace BountyContractRevamp;

public partial class BountyContractRevamp
{
    private static void AddBountyShopTradingFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_shop_is_open()
            {
                var _trade = instance_find(o_trade_inventory, 0)
                if (!instance_exists(_trade)
                    || variable_instance_get_ext(_trade, ""bounty_shop_closing"", false))
                    return false
                var _contract = _trade.owner
                return instance_exists(_contract)
                    && variable_instance_exists(_contract, ""data"")
                    && is_numeric(_contract.data) && ds_exists(_contract.data, ds_type_map)
                    && ds_map_find_value_ext(_contract.data, ""idName"", """") == ""bounty_shop_contract""
            }
        ", "scr_bounty_shop_is_open");

        Msl.AddFunction(@"
            function scr_bounty_shop_update_special_price()
            {
                var _item = argument[0]
                if (!instance_exists(_item))
                    return false
                var _is_bill = _item.object_index == o_inv_exchange_bill
                var _is_cache = _item.object_index == asset_get_index(""o_inv_bounty_cache"")
                var _is_pouch = _item.object_index == asset_get_index(""o_inv_bounty_moneybag"")
                if (!_is_bill && !_is_cache && !_is_pouch)
                    return false

                var _shop_open = scr_bounty_shop_is_open()
                var _trade = instance_find(o_trade_inventory, 0)
                var _buying = _shop_open && _item.owner == _trade
                if (_is_bill)
                {
                    // The face value is stack, not a number of separately priced bills.
                    _item.price = _buying ? math_round(_item.stack * 1.03) : 0
                    return true
                }

                if (_is_pouch)
                {
                    var _level = clamp(round(ds_map_find_value_ext(_item.data, ""bp_level"", 1)), 1, 4)
                    var _pouch_prices = [10000, 16000, 25000, 50000]
                    _item.base_price = _pouch_prices[_level - 1]
                    _item.price = _item.base_price
                    return true
                }

                var _price = _item.base_price
                if (_shop_open)
                {
                    var _contract = _trade.owner
                    var _multiplier = _buying ? _contract.bounty_shop_buy_multiplier
                        : _contract.bounty_shop_sell_multiplier
                    _price = max(1, math_round(_item.base_price * _multiplier))
                }
                _item.price = _price
                return true
            }
        ", "scr_bounty_shop_update_special_price");
    }

    private static void PatchBountyShopTrading()
    {
        Msl.LoadGML("gml_GlobalScript_scr_gold_count")
            .MatchFrom("if (argument0 && scr_is_brynn())")
            .ReplaceBy("if (argument0 && (scr_is_brynn() || scr_bounty_shop_is_open()))")
            .Save();

        Msl.LoadGML("gml_GlobalScript_scr_gold_write_off")
            .MatchFrom("function scr_gold_write_off(")
            .ReplaceBy("function scr_gold_write_off(argument0, argument1, argument2, argument3, argument4)")
            .MatchFrom("var _ownerObjectIndex = -4")
            .InsertAbove(@"
                if (argument4 == undefined)
                    argument4 = noone
            ")
            .MatchFrom("if (argument2 && scr_is_brynn())")
            .ReplaceBy("if (argument2 && (scr_is_brynn() || scr_bounty_shop_is_open()))")
            .MatchFrom("if ((!_trade_inv_exists) || scr_array_get_index(_checkingArray, owner) == -1)")
            .ReplaceBy("if (id != argument4 && ((!_trade_inv_exists) || scr_array_get_index(_checkingArray, owner) == -1))")
            .Save();

        Msl.LoadGML("gml_GlobalScript_scr_trade_item")
            .MatchFrom("var _gold_count = o_trade_inventory.owner.gold")
            .InsertAbove(@"
                var _bounty_transaction = scr_bounty_shop_is_open()
                if (_bounty_transaction)
                {
                    if (argument0 == o_trade_inventory && argument2.object_index == o_inv_exchange_bill)
                        return 0
                    scr_bounty_shop_update_special_price(argument2)
                    scr_gold_count()
                }
                var _bounty_transaction_price = argument2.price
            ")
            .MatchFrom("var gold_left = price")
            .InsertAbove(@"
                // Item placement can refresh its quote; this transaction keeps the accepted price.
                if (_bounty_transaction)
                    price = _bounty_transaction_price
            ")
            .MatchFrom("scr_gold_write_off(price, argument1.id, true)")
            .ReplaceBy(@"scr_gold_write_off(price, argument1.id, !_bounty_transaction || !_target_is_trader,
                false, _bounty_transaction ? id : noone)")
            .MatchFrom("instance_exists(o_inv_moneybag_trade)")
            .InsertAbove(@"
                if (_bounty_transaction && instance_exists(argument2))
                    scr_bounty_shop_update_special_price(argument2)
            ")
            .Save();

        Msl.LoadGML("gml_Object_o_inv_slot_Step_2")
            .MatchFrom("scr_item_attach_to_cell(id, _select_cell)")
            .InsertBelow(@"
                // This anchor is inside the selected-item placement branch, so the quote is
                // refreshed only after a real move instead of once per inventory slot per frame.
                if (scr_bounty_shop_is_open()
                    && (object_index == o_inv_exchange_bill
                        || object_index == asset_get_index(""o_inv_bounty_cache"")
                        || object_index == asset_get_index(""o_inv_bounty_moneybag""))
                    && scr_bounty_shop_update_special_price(id))
                    scr_gold_count()
            ")
            .Save();

        Msl.LoadGML("gml_Object_o_hoverConsum_Other_20")
            .MatchFrom("if (base_price != 0)")
            .ReplaceBy(@"if (base_price != 0 || (object_index == o_inv_exchange_bill
                && scr_bounty_shop_is_open() && owner == o_trade_inventory.id && price > 0))")
            .Save();
    }
}
