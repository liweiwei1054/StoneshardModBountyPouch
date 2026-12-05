using ModShardLauncher;

namespace BountyContractRevamp;

public partial class BountyContractRevamp
{
    private static void AddBountyCollectionFunctions()
    {
        Msl.AddFunction(@"
            function scr_bounty_revamp_unique_pool()
            {
                var _all = []
                var _missing = []
                var _level = round(argument[0])
                if (_level < 3 || _level > 5
                    || !variable_global_exists(""weapons_csv"")
                    || !variable_global_exists(""armor_csv"")
                    || !variable_global_exists(""weapons_stat""))
                    return [_all, _missing]
                if (!is_array(global.weapons_csv) || !is_array(global.armor_csv)
                    || !is_numeric(global.weapons_stat)
                    || !ds_exists(global.weapons_stat, ds_type_map))
                    return [_all, _missing]

                var _collected = undefined
                if (variable_global_exists(""characterDataMap"")
                    && is_numeric(global.characterDataMap)
                    && ds_exists(global.characterDataMap, ds_type_map))
                    _collected = scr_atr(""specialItemsPool"")
                var _has_collected = !__is_undefined(_collected)
                    && is_numeric(_collected) && ds_exists(_collected, ds_type_list)
                var _tables = [global.weapons_csv, global.armor_csv]
                for (var _table_index = 0; _table_index < array_length(_tables); _table_index++)
                {
                    var _table = _tables[_table_index]
                    var _rows = array_height_2d(_table)
                    for (var _row = 0; _row < _rows; _row++)
                    {
                        var _tier = string_to_real(string(scr_csv_colum_parse(""Tier"", _row, _table)))
                        if (_tier != _level || scr_csv_colum_parse(""rarity"", _row, _table) != ""Unique"")
                            continue

                        var _tags = string_split_custom(string(scr_csv_colum_parse(""tags"", _row, _table)), "" "")
                        var _has_unique_tag = false
                        var _restricted = false
                        for (var _tag_index = 0; _tag_index < array_length(_tags); _tag_index++)
                        {
                            if (_tags[_tag_index] == ""unique"")
                                _has_unique_tag = true
                            if (_tags[_tag_index] == ""special"" || _tags[_tag_index] == ""WIP"")
                                _restricted = true
                        }
                        if (!_has_unique_tag || _restricted)
                            continue
                        var _name = _table[_row][0]
                        if (!scr_inventory_check_weapon_number(_name))
                            continue

                        array_push(_all, _name)
                        if (!_has_collected || ds_list_find_index(_collected, _name) == -1)
                            array_push(_missing, _name)
                    }
                }
                return [_all, _missing]
            }
        ", "scr_bounty_revamp_unique_pool");

        Msl.AddFunction(@"
            function scr_bounty_revamp_unique_progress()
            {
                var _pool = scr_bounty_revamp_unique_pool(argument[0])
                var _total = array_length(_pool[0])
                return [_total - array_length(_pool[1]), _total]
            }
        ", "scr_bounty_revamp_unique_progress");

        Msl.AddFunction(@"
            function scr_bounty_revamp_artifact_pool()
            {
                var _all = []
                var _missing = []
                if (!variable_global_exists(""consum_stat_data"")
                    || !is_numeric(global.consum_stat_data)
                    || !ds_exists(global.consum_stat_data, ds_type_map))
                    return [_all, _missing]
                var _collected = undefined
                if (variable_global_exists(""characterDataMap"")
                    && is_numeric(global.characterDataMap)
                    && ds_exists(global.characterDataMap, ds_type_map))
                    _collected = scr_atr(""specialItemsPool"")
                var _has_collected = !__is_undefined(_collected)
                    && is_numeric(_collected) && ds_exists(_collected, ds_type_list)
                var _keys = ds_map_keys_to_array(global.consum_stat_data)
                for (var _i = 0; _i < array_length(_keys); _i++)
                {
                    var _item_id = _keys[_i]
                    if (_item_id == ""bounty_cache"")
                        continue
                    var _item_data = ds_map_find_value(global.consum_stat_data, _item_id)
                    if (!is_numeric(_item_data) || !ds_exists(_item_data, ds_type_map))
                        continue
                    var _cat = ds_map_find_value_ext(_item_data, ""Cat"", """")
                    var _subcat = ds_map_find_value_ext(_item_data, ""Subcat"", """")
                    var _tags = ds_map_find_value_ext(_item_data, ""tags"", """")
                    var _object = asset_get_index(""o_inv_"" + _item_id)
                    // Match vanilla treasure rolls: quest and special entries are not random loot.
                    if (_cat != ""treasure"" || _subcat == ""quest""
                        || _tags == ""special"" || _tags == ""special exc""
                        || !object_exists(_object))
                        continue
                    array_push(_all, _item_id)
                    if (!_has_collected || ds_list_find_index(_collected, _item_id) == -1)
                        array_push(_missing, _item_id)
                }
                return [_all, _missing]
            }
        ", "scr_bounty_revamp_artifact_pool");

        Msl.AddFunction(@"
            function scr_bounty_revamp_artifact_progress()
            {
                var _pool = scr_bounty_revamp_artifact_pool()
                var _total = array_length(_pool[0])
                return [_total - array_length(_pool[1]), _total]
            }
        ", "scr_bounty_revamp_artifact_progress");

        Msl.AddFunction(@"
            function scr_bounty_revamp_collection_text()
            {
                var _unique_collected = 0
                var _unique_total = 0
                for (var _level = 3; _level <= 5; _level++)
                {
                    var _progress = scr_bounty_revamp_unique_progress(_level)
                    _unique_collected += _progress[0]
                    _unique_total += _progress[1]
                }
                var _artifact = scr_bounty_revamp_artifact_progress()
                var _unique_count = string(_unique_collected) + ""/"" + string(_unique_total)
                var _artifact_count = string(_artifact[0]) + ""/"" + string(_artifact[1])
                if (global.language == 3)
                    return ""~dp~独一无二~/~收集："" + _unique_count + chr(10)
                        + ""~y~文物收集~/~："" + _artifact_count
                return ""~dp~Unique~/~ collection: "" + _unique_count + chr(10)
                    + ""~y~Artifact collection~/~: "" + _artifact_count
            }
        ", "scr_bounty_revamp_collection_text");
    }
}
