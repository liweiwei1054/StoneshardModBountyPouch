function scr_gold_count(argument0, argument1, argument2) //gml_Script_scr_gold_count
{
    if (argument0 == undefined)
        argument0 = true
    if (argument1 == undefined)
        argument1 = false
    if (argument2 == undefined)
        argument2 = false
    var _gold = 0
    if (!instance_exists(o_player))
        return 0;
    o_player.gold = 0
    with (o_inv_gold)
    {
        if (instance_is(owner, o_inventory) || instance_is(owner, o_container_parent))
            o_player.gold += stack
    }
    with (c_inv_moneybag)
    {
        if ((!is_open) && instance_exists(owner))
        {
            if (owner.object_index == o_inventory || object_is_ancestor(owner.object_index, o_container_parent))
                o_player.gold += ds_map_find_value(data, "Stack")
        }
    }
    _gold = o_player.gold
    if (argument0 && scr_is_brynn())
    {
        with (o_inv_exchange_bill)
        {
            if (instance_is(owner, o_inventory) || instance_is(owner, o_container_backpack))
                _gold += stack
        }
    }
    if ((!argument1) && (argument2 || (instance_exists(o_stash_inventory) && instance_exists(o_trade_inventory))))
    {
        with (o_inv_gold)
        {
            if instance_is(owner, o_stash_inventory_right)
                _gold += stack
        }
        with (c_inv_moneybag)
        {
            if instance_is(owner, o_stash_inventory_right)
                _gold += ds_map_find_value(data, "Stack")
        }
        _gold += scr_gold_count_stash(global.caravanStashDataList1, argument2)
        _gold += scr_gold_count_stash(global.caravanStashDataList2, argument2)
        _gold += scr_gold_count_stash(global.caravanStashDataList3, argument2)
        _gold += scr_gold_count_stash(global.caravanStashDataList4, argument2)
    }
    o_player.all_money = _gold
    return _gold;
}

function scr_is_brynn() //gml_Script_scr_is_brynn
{
    if (0 || global.playerGridX == -4)
        return false;
    var brynn = scr_glmap_getLocation("Brynn")
    if (global.locationX >= brynn.x && global.locationX <= (brynn.x + 1) && global.locationY >= brynn.y && global.locationY <= (brynn.y + 1))
        return true;
    return false;
}

function scr_gold_count_stash(argument0, argument1) //gml_Script_scr_gold_count_stash
{
    if (argument1 == undefined)
        argument1 = false
    if (!argument1)
    {
        if ((!instance_exists(o_stash_inventory)) || argument0 == o_stash_inventory.stashList)
            return 0;
    }
    var _gold_count = 0
    var _stash_list_size = ds_list_size(argument0)
    for (var i = 0; i < _stash_list_size; i++)
    {
        var _item = ds_list_find_value(argument0, i)
        if (ds_list_find_value(_item, 0) == "o_inv_gold")
            _gold_count += ds_list_find_value(_item, 6)
        else
            _gold_count += ds_map_find_value_ext(ds_list_find_value(_item, 1), "Stack", 0)
    }
    return _gold_count;
}

