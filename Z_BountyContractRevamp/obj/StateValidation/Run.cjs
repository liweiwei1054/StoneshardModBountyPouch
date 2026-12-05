const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

// Execute extracted production functions. Engine APIs, not reward state machines,
// are mocked; native cell placement, serialization, and rendered UI remain untested.
const project = path.resolve(__dirname, '..', '..');
const sourceFiles = ['BountyCommissions.cs', 'BountyBlueprintPity.cs', 'BountyContractRevamp.cs', 'BountyProgress.cs',
    'BountyCommissionJournal.cs', 'BountyCommissionDialogue.cs', 'BountyShopTrading.cs'];
const production = new Map();
for (const file of sourceFiles) {
    if (!fs.existsSync(path.join(project, file))) continue;
    const source = fs.readFileSync(path.join(project, file), 'utf8');
    const pattern = /Msl\.AddFunction\(@"((?:""|[^"])*)",\s*"([^"]+)"\);/g;
    for (const match of source.matchAll(pattern))
        production.set(match[2], match[1].replaceAll('""', '"'));
}
const executeNames = [...production.keys()].filter(name => name.startsWith('scr_bounty_revamp_commission_')
    || name.startsWith('scr_bounty_revamp_blueprint_') || name.startsWith('scr_bounty_revamp_dialogue_'));
executeNames.push('scr_bounty_shop_get_rank', 'scr_bounty_shop_get_pouch_level',
    'scr_bounty_get_difficulty_multiplier', 'scr_bounty_pouch_saved_list_has_object', 'scr_bounty_pouch_player_has_object',
    'scr_bounty_revamp_kill_qualifies', 'scr_bounty_get_chance',
    'scr_bounty_revamp_is_commission_boss', 'scr_bounty_revamp_allow_full_notice', 'scr_bounty_revamp_carried_contract');
const cacheHoverNames = ['scr_bounty_shop_is_open', 'scr_bounty_shop_update_special_price',
    'scr_bounty_cache_get_price', 'scr_bounty_cache_item_ensure'];
const progressSource = fs.readFileSync(path.join(project, 'BountyProgress.cs'), 'utf8');
const hoverRefreshMatch = progressSource.match(/private static void PatchBountyProgressHover\(\)[\s\S]*?\.InsertAbove\(@"((?:""|[^"])*)"\)/);
assert.ok(hoverRefreshMatch, 'production hover refresh source missing');
const hoverRefreshGml = hoverRefreshMatch[1].replaceAll('""', '"');

// Use the extracted game's quest APIs so the tests exercise the same task layout.
const nativeSource = path.resolve(project, '..', '..', '..', '数据', 'unt10');
const nativeNames = ['scr_quest_init', 'scr_quest_get', 'scr_quest_start', 'scr_quest_set_progress',
    'scr_quest_get_progress', 'scr_quest_set_complete', 'scr_quest_set_failed', 'scr_quest_get_started',
    'scr_quest_get_complete', 'scr_quest_get_field', 'scr_quest_set_field', 'scr_quest_set_timestamp',
    'scr_quest_discard', 'scr_journalTaskAdd', 'scr_journalTaskDelete', 'scr_journalTaskExists',
    'scr_journalDiaryComplete', 'scr_journalDiaryTargetsComplete'];
const nativeProduction = new Map(nativeNames.map(name => [name,
    fs.readFileSync(path.join(nativeSource, `gml_GlobalScript_${name}.gml`), 'utf8')]));
const nativeDiaryEvents = new Map(['Alarm_0', 'Other_12', 'Other_13'].map(name => [name,
    fs.readFileSync(path.join(nativeSource, `gml_Object_o_diary_${name}.gml`), 'utf8')]));

function tokens(source) {
    const result = [];
    const lexer = /\s+|\/\/[^\r\n]*|\/\*[\s\S]*?\*\/|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|[A-Za-z_][A-Za-z_0-9]*|./gy;
    while (lexer.lastIndex < source.length) {
        const match = lexer.exec(source);
        assert.ok(match, 'unrecognized source token');
        result.push({ value: match[0], start: match.index, end: lexer.lastIndex });
    }
    return result;
}

function significant(token) {
    return !/^\s|^\/\//.test(token.value) && !token.value.startsWith('/*');
}

let temporary = 0;
function translate(source) {
    const items = tokens(source);
    function next(index) {
        while (index < items.length && !significant(items[index])) index++;
        return index;
    }
    function blockEnd(index, open, end) {
        let depth = 0;
        for (let i = index; i < items.length; i++) {
            if (items[i].value === open) depth++;
            else if (items[i].value === end && --depth === 0) return i;
        }
        throw new Error('unbalanced delimiters');
    }
    let output = '';
    let cursor = 0;
    for (let i = 0; i < items.length; i++) {
        const token = items[i];
        if (token.value !== 'with' && token.value !== 'repeat') continue;
        const expressionOpen = next(i + 1);
        assert.equal(items[expressionOpen].value, '(');
        const expressionClose = blockEnd(expressionOpen, '(', ')');
        const expression = source.slice(items[expressionOpen].end, items[expressionClose].start);
        const bodyStart = next(expressionClose + 1);
        let body;
        let finish;
        if (items[bodyStart].value === '{') {
            const bodyClose = blockEnd(bodyStart, '{', '}');
            body = source.slice(items[bodyStart].end, items[bodyClose].start);
            finish = bodyClose;
        } else {
            let depth = 0;
            finish = bodyStart;
            for (; finish < items.length; finish++) {
                const value = items[finish].value;
                if (value === '(' || value === '[') depth++;
                if (value === ')' || value === ']') depth--;
                if (depth === 0 && (value === ';' || /^\s*$/.test(value) && /\r|\n/.test(value))) break;
            }
            body = source.slice(items[bodyStart].start, items[finish].start);
        }
        const symbol = `__gml_scope_${temporary++}`;
        output += source.slice(cursor, token.start);
        if (token.value === 'with') {
            output += `for (const ${symbol} of __gml_instances(${expression})) {\n`;
            output += `__gml_with_stack.push(${symbol}); try { with (${symbol}) {\n`;
            output += translate(body);
            output += '\n} } finally { __gml_with_stack.pop(); } }';
        } else {
            output += `for (var ${symbol} = 0, ${symbol}_count = ${expression}; ${symbol} < ${symbol}_count; ${symbol}++) {\n`;
            output += translate(body);
            output += '\n}';
        }
        cursor = items[finish].end;
        i = finish;
    }
    output += source.slice(cursor);
    return output.replace(/\bfunction (\w+)\(\)/g, 'function $1(...argument)')
        .replace(/\bargument_count\b/g, 'argument.length')
        .replace(/\bexit\s*;/g, 'return;');
}

function world(options = {}) {
    const structs = new Map();
    const instances = [];
    const assets = new Map();
    const logs = [];
    const rankEvents = [];
    const containerAttempts = [];
    const diaryUpdates = [];
    const eventCalls = [];
    const nativeDialogueCalls = [];
    const nativeDialogueStarts = [];
    const nativeAvatarCalls = [];
    const stats = new Map();
    let dsNext = 100000;
    let assetNext = 1;
    let randomCalls = 0;
    let ensureCalls = 0;
    let gameTimestamp = 100;
    const global = { language: 3, bounty_difficulty: options.difficulty || '标准' };
    const attributes = new Map();
    function asset(name) {
        if (!assets.has(name)) assets.set(name, assetNext++);
        return assets.get(name);
    }
    for (const name of ['o_inventory', 'o_inv_slot', 'o_trade_inventory', 'o_inv_bounty_shop_contract',
        'o_inv_bounty_moneybag', 'o_inv_bounty_basket', 'o_inv_recipe_bounty_basket_recipe',
        'o_loot_bounty_shop_contract', 'o_inv_backpack', 'o_stash', 'o_enemy', 'o_player',
        'o_diary', 'o_journal', 'o_journalTasksRender', 'o_journalTaskButton', 'o_button',
        'o_bounty_revamp_commission_journal_button', 'o_dialogue', 'o_context_menu',
        'o_stash_inventory', 'o_ingame_menu_button', 'o_craftingMenu', 's_bounty_shop_avatar',
        'o_diary_container']) asset(name);
    const invTypes = new Set(['o_inv_bounty_shop_contract', 'o_inv_bounty_moneybag',
        'o_inv_bounty_basket', 'o_inv_recipe_bounty_basket_recipe', 'o_inv_backpack'].map(asset));
    function map(entries = []) {
        const handle = dsNext++;
        structs.set(handle, new Map(entries));
        return handle;
    }
    function list(entries = []) {
        const handle = dsNext++;
        structs.set(handle, Array.from(entries));
        return handle;
    }
    function instance(name, fields = {}) {
        const item = { object_index: asset(name), slotDestroyed: false, alive: true, ...fields };
        item.id = item;
        instances.push(item);
        return item;
    }
    const inventory = instance('o_inventory');
    const contract = instance('o_inv_bounty_shop_contract', {
        owner: inventory, data: map([['idName', 'bounty_shop_contract'],
            ['bounty_shop_points', options.points || 0], ['bounty_shop_restock_timestamp', 100]])
    });
    function pouch(level = 4, capacity = 0, owner = inventory, name = 'o_inv_bounty_moneybag') {
        return instance(name, { owner, capacity, data: map([['bp_level', level], ['lootList', list()]]) });
    }
    function savedRecipe(container) {
        const items = structs.get(structs.get(container.data).get('lootList'));
        items.push(list(['o_inv_recipe_bounty_basket_recipe', map()]));
    }
    global.characterDataMap = map();
    global.questsDataMap = map();
    global.journalDataMap = map(['questsList', 'tasksCompletedList', 'tasksFailedList']
        .map(key => [key, list()]));
    global.quest_text = map();
    const player = instance('o_player');
    const resolveInstance = value => typeof value === 'object' ? value
        : instances.find(item => item.alive && item.object_index === value);
    const context = {
        global,
        current_time: 0,
        room_speed: 60,
        o_inventory: asset('o_inventory'), o_inv_slot: asset('o_inv_slot'), o_trade_inventory: asset('o_trade_inventory'),
        o_player: asset('o_player'), o_diary: asset('o_diary'), o_journal: asset('o_journal'),
        o_journalTasksRender: asset('o_journalTasksRender'), o_journalTaskButton: asset('o_journalTaskButton'),
        o_dialogue: asset('o_dialogue'), o_context_menu: asset('o_context_menu'),
        o_stash_inventory: asset('o_stash_inventory'), o_ingame_menu_button: asset('o_ingame_menu_button'),
        o_craftingMenu: asset('o_craftingMenu'),
        noone: -4, ds_type_map: 'map', ds_type_list: 'list', ev_alarm: 2,
        __gml_with_stack: [],
        __gml_instances: value => typeof value === 'object'
            ? instances.filter(item => item === value && item.alive)
            : instances.filter(item => item.alive && (value === asset('o_inv_slot')
                ? invTypes.has(item.object_index) : item.object_index === value)),
        instance_exists: value => typeof value === 'object' && value !== null
            ? instances.includes(value) && value.alive
            : instances.some(item => item.alive && item.object_index === value),
        asset_get_index: name => assets.has(name) ? assets.get(name) : -1,
        script_execute: (id, ...args) => {
            const name = [...assets].find(entry => entry[1] === id)?.[0];
            assert.equal(typeof context[name], 'function', `missing script ${name}`);
            return context[name](...args);
        },
        variable_instance_exists: (item, key) => Object.hasOwn(resolveInstance(item) || {}, key),
        variable_instance_get_ext: (item, key, fallback) => Object.hasOwn(resolveInstance(item) || {}, key)
            ? resolveInstance(item)[key] : fallback,
        variable_instance_set: (item, key, value) => { resolveInstance(item)[key] = value; },
        variable_global_exists: key => Object.hasOwn(global, key),
        is_string: value => typeof value === 'string',
        is_struct: value => value !== null && typeof value === 'object' && !Array.isArray(value),
        json_parse: JSON.parse,
        variable_struct_exists: (value, key) => Object.hasOwn(value, key),
        variable_struct_get: (value, key) => value[key],
        variable_struct_set: (value, key, contents) => { value[key] = contents; },
        variable_struct_get_names: value => Object.keys(value),
        is_numeric: value => typeof value === 'number' || instances.includes(value),
        ds_exists: (handle, type) => type === 'map' ? structs.get(handle) instanceof Map : Array.isArray(structs.get(handle)),
        ds_map_exists: (handle, key) => structs.get(handle).has(key),
        ds_map_find_value_ext: (handle, key, fallback) => structs.get(handle).has(key) ? structs.get(handle).get(key) : fallback,
        ds_map_find_value: (handle, key) => structs.get(handle).get(key),
        ds_map_set: (handle, key, value) => structs.get(handle).set(key, value),
        ds_map_add: (handle, key, value) => structs.get(handle).set(key, value),
        ds_map_replace: (handle, key, value) => structs.get(handle).set(key, value),
        ds_map_add_map: (handle, key, value) => structs.get(handle).set(key, value),
        ds_map_add_list: (handle, key, value) => structs.get(handle).set(key, value),
        ds_map_delete: (handle, key) => structs.get(handle).delete(key),
        ds_map_clear: handle => structs.get(handle).clear(),
        __dsDebuggerMapCreate: map, __dsDebuggerListCreate: list,
        __dsDebuggerMapDestroy: handle => { structs.delete(handle); return -4; },
        __dsDebuggerListDestroy: handle => { structs.delete(handle); return -4; },
        __dsDebuggerListClear: handle => { structs.get(handle).length = 0; },
        ds_list_size: handle => structs.get(handle).length,
        ds_list_find_index: (handle, value) => structs.get(handle).indexOf(value),
        ds_list_find_value: (handle, index) => structs.get(handle)[index],
        ds_list_add: (handle, ...values) => structs.get(handle).push(...values),
        ds_list_find_value_ext: (handle, index, fallback) => structs.get(handle)[index] ?? fallback,
        ds_list_replace: (handle, index, value) => { structs.get(handle)[index] = value; },
        ds_list_delete: (handle, index) => structs.get(handle).splice(index, 1),
        ds_list_clear: handle => { structs.get(handle).length = 0; },
        ds_list_empty: handle => structs.get(handle).length === 0,
        ds_list_mark_as_list: () => {},
        scr_atr: key => attributes.get(key), __is_undefined: value => value === undefined,
        array_push: (array, ...values) => array.push(...values), array_length: array => array.length,
        round: Math.round, floor: Math.floor, min: Math.min, max: Math.max,
        clamp: (value, low, high) => Math.min(Math.max(value, low), high), string: String, chr: String.fromCharCode,
        irandom: bound => randomCalls++ % (bound + 1),
        scr_actionsLogAddMessage: message => logs.push(message),
        scr_timeGetTimestamp: () => gameTimestamp,
        scr_journalDiaryUpdate: (...args) => diaryUpdates.push(args),
        scr_dialogue_quest_update_journal: questId => diaryUpdates.push([questId]),
        scr_dialogue_context_create: (...args) => {
            const result = { nativeDialogue: true, args };
            nativeDialogueCalls.push({ args, result });
            return result;
        },
        scr_dialogue_context_set: value => { global.dialogue_current = value; },
        scr_dialogue_start: (root, variables) => {
            const owner = context.__gml_with_stack.at(-1);
            assert.equal(owner, player, 'native dialogue must be started in player context');
            const dialogue = context.scr_bounty_revamp_dialogue_context_create(root, variables);
            assert.ok(dialogue && typeof dialogue === 'object', 'native dialogue must receive a valid context');
            const result = instance('o_dialogue', { owner, dialog_id: dialogue });
            nativeDialogueStarts.push({ root, variables, owner, dialogue, result });
            return result;
        },
        dialogue_get_speaker: key => global.dialogue_current?.Speakers?.[String(key)],
        dialogue_get_avatar: (...args) => {
            const result = ['native-avatar', 'native-name'];
            nativeAvatarCalls.push({ args, result });
            return result;
        },
        scr_questItemRetrievalUpdateInfo: () => {},
        scr_characterStatsUpdateAdd: (key, amount) => stats.set(key, (stats.get(key) || 0) + amount),
        questText: key => structs.get(global.quest_text).get(key) ?? key,
        event_user: number => {
            const owner = context.__gml_with_stack.at(-1);
            // Native diary Other_10 builds GUI targets, then enters the show state.
            if (options.diaryEvents && owner?.object_index === asset('o_diary') && number === 0)
                owner.stateEvent = 1;
        },
        event_perform: (...args) => {
            const owner = context.__gml_with_stack.at(-1);
            eventCalls.push({ owner, args });
            if (options.diaryEvents && owner?.object_index === asset('o_diary') && args[0] === 2 && args[1] === 0)
                context.__native_diary_Alarm_0();
        },
        instance_destroy: value => {
            const owner = resolveInstance(value ?? context.__gml_with_stack.at(-1));
            if (owner) owner.alive = false;
        },
        scr_guiContainerChildrenDestroy: owner => {
            const children = structs.get(owner.guiChildrenList);
            for (const child of children) child.alive = false;
            children.length = 0; owner.guiChildrenCount = 0;
        },
        scr_approach: (value, target, amount) => value < target ? Math.min(target, value + amount)
            : Math.max(target, value - amount),
        scr_guiContentUpdate: () => {},
        scr_guiVisibleUpdate: () => {},
        scr_container_add_new_item: (object, amount) => {
            const item = context.__gml_with_stack.at(-1);
            assert.ok(item && instances.includes(item), 'container call must run in instance context');
            assert.equal(object, asset('o_inv_recipe_bounty_basket_recipe'));
            assert.equal(amount, 1);
            containerAttempts.push(item);
            if (item.capacity <= 0 || item.rejectAdd) return false;
            item.capacity--;
            savedRecipe(item);
            return true;
        },
        scr_bounty_pouch_item_ensure: item => { ensureCalls++; return item.alive && !item.slotDestroyed; },
        scr_bounty_shop_item_ensure: item => {
            item.mid_text = context.scr_bounty_revamp_commission_summary(item)
                + '\n' + context.scr_bounty_revamp_blueprint_summary(item);
            return true;
        },
        scr_bounty_revamp_rank_up: (...args) => rankEvents.push(args)
    };
    for (const name of executeNames.concat(nativeNames,
        ['scr_bounty_shop_item_ensure', 'scr_bounty_pouch_item_ensure', 'scr_bounty_revamp_rank_up',
            'scr_dialogue_start']))
        asset(name);
    vm.createContext(context);
    for (const [name, source] of nativeProduction)
        vm.runInContext(translate(source), context, { filename: name });
    for (const [name, source] of nativeDiaryEvents)
        vm.runInContext(`function __native_diary_${name}() { with (__gml_with_stack.at(-1)) {\n${translate(source)}\n} }`,
            context, { filename: `o_diary_${name}` });
    for (const name of executeNames) {
        assert.ok(production.has(name), `production source missing ${name}`);
        vm.runInContext(translate(production.get(name)), context, { filename: name });
    }
    const data = structs.get(contract.data);
    function diary(fields = {}) {
        const targetsContainer = instance('o_diary_container', { guiChildrenCount: 0, guiChildrenList: list() });
        return instance('o_diary', { map: -4, mapNext: -4, hasNext: false, quest: false, newest: false,
            questNext: false, newestNext: false, infoText: -4, targetsContainer, image_alpha: 0,
            stateEvent: -4, alarm: [-1], ...fields });
    }
    function diaryEvent(owner, name) {
        context.__gml_with_stack.push(owner);
        try { return context[`__native_diary_${name}`](); }
        finally { context.__gml_with_stack.pop(); }
    }
    function advanceAlarms(owner, frames) {
        for (let i = 0; i < frames; i++) {
            if (owner.alarm[0] <= 0) continue;
            owner.alarm[0]--;
            if (owner.alarm[0] === 0) {
                owner.alarm[0] = -1;
                diaryEvent(owner, 'Alarm_0');
            }
        }
    }
    return {
        context, contract, data, structs, instances, assets, inventory, player, logs, rankEvents, containerAttempts,
        diaryUpdates, eventCalls, nativeDialogueCalls, nativeDialogueStarts, nativeAvatarCalls, stats,
        character: structs.get(global.characterDataMap),
        pouch, instance, map, list, attributes, savedRecipe, diary, diaryEvent, advanceAlarms,
        randomCalls: () => randomCalls, ensureCalls: () => ensureCalls,
        setTimestamp: value => { gameTimestamp = value; },
        setRealTime: value => { context.current_time = value; },
        call: (suffix, ...args) => context[`scr_bounty_revamp_${suffix}`](contract, ...args),
        enemy: faction => instance('o_enemy', { faction_key: faction }),
        menu: () => {
            const names = list(), descriptions = list();
            context.scr_bounty_revamp_commission_add_menu(contract, names, descriptions);
            return { names: structs.get(names), descriptions: structs.get(descriptions) };
        },
        state: () => context.scr_bounty_revamp_commission_query(contract),
        progress: () => data.get('bounty_revamp_commission_progress'),
        kills: () => data.get('bounty_revamp_blueprint_kills'),
        delivered: () => data.get('bounty_revamp_blueprint_delivered')
    };
}

let passed = 0;
function check(name, body) {
    body();
    console.log(`PASS ${name}`);
    passed++;
}

function cacheHoverWorld() {
    const maps = new Map(), assets = new Map(), objects = new Set(), instances = new Set(), calls = [];
    let nextMap = 100000, nextAsset = 1;
    function asset(name, object = false) {
        if (!assets.has(name)) assets.set(name, nextAsset++);
        if (object) objects.add(assets.get(name));
        return assets.get(name);
    }
    function map(entries = []) {
        const handle = nextMap++;
        maps.set(handle, new Map(entries));
        return handle;
    }
    function instance(name, fields = {}) {
        const item = { object_index: asset(name, true),
            idName: '', name: '', base_price: 0, price: 0, can_stack: true, charge: 0,
            delete_after_use: true, can_equip: false, additional_category: '',
            sprite_index: -1, image_index: 0, s_index: -1, i_index: 0, image_speed: 0,
            mid_text: '', desc: '', ...fields };
        item.id = item;
        instances.add(item);
        return item;
    }
    for (const name of ['o_inventory', 'o_trade_inventory', 'o_inv_exchange_bill', 'o_inv_bounty_cache', 'o_loot_bounty_cache',
        'o_inv_bounty_shop_contract', 'o_loot_bounty_shop_contract', 'o_inv_bounty_moneybag']) asset(name, true);
    for (let level = 1; level <= 6; level++) {
        asset(`s_inv_bounty_cache_lv${level}`);
        asset(`s_loot_bounty_cache_lv${level}`);
    }
    const consumables = [];
    for (let level = 1; level <= 5; level++) {
        const name = `ordinary_tier_${level}`;
        asset(`o_inv_${name}`, true);
        consumables.push([name, map([['Cat', 'food'], ['tier', level], ['Price', level * 3000]])]);
    }
    for (const [name, price] of [['artifact_a', 12000], ['artifact_b', 24000]]) {
        asset(`o_inv_${name}`, true);
        consumables.push([name, map([['Cat', 'treasure'], ['Price', price]])]);
    }
    asset('o_inv_quest_artifact', true);
    consumables.push(['quest_artifact', map([['Cat', 'treasure'], ['Subcat', 'quest'], ['Price', 999999]])]);
    consumables.push(['bounty_cache', map([['Cat', 'treasure'], ['Price', 999999]])]);
    const context = {
        global: { language: 0,
            weapons_csv: Array.from({ length: 5 }, (_, index) => ({ Tier: index + 1, Price: (index + 1) * 1000 })),
            armor_csv: Array.from({ length: 5 }, (_, index) => ({ Tier: index + 1, Price: (index + 1) * 2000 })),
            consum_stat_data: map(consumables) },
        noone: -4, ds_type_map: 'map', __gml_with_stack: [],
        o_trade_inventory: assets.get('o_trade_inventory'), o_inv_exchange_bill: assets.get('o_inv_exchange_bill'),
        __gml_instances: item => instances.has(item) ? [item] : [],
        instance_exists: item => instances.has(item),
        instance_find: (object, index) => Array.from(instances).filter(item => item.object_index === object)[index] ?? -4,
        variable_instance_exists: (item, key) => instances.has(item) && Object.hasOwn(item, key),
        variable_instance_get_ext: (item, key, fallback) => instances.has(item) && Object.hasOwn(item, key) ? item[key] : fallback,
        is_numeric: value => typeof value === 'number',
        ds_exists: (handle, type) => type === 'map' && maps.has(handle),
        ds_map_find_value_ext: (handle, key, fallback) => maps.get(handle).has(key) ? maps.get(handle).get(key) : fallback,
        ds_map_find_value: (handle, key) => maps.get(handle).get(key),
        ds_map_set: (handle, key, value) => maps.get(handle).set(key, value),
        ds_map_keys_to_array: handle => Array.from(maps.get(handle).keys()),
        asset_get_index: name => assets.get(name) ?? -1,
        object_exists: object => objects.has(object),
        array_length: array => array.length, array_height_2d: table => table.length,
        scr_csv_colum_parse: (column, row, table) => table[row][column],
        string_to_real: Number, string: String, round: Math.round, math_round: Math.round, max: Math.max,
        clamp: (value, low, high) => Math.min(Math.max(value, low), high), chr: String.fromCharCode,
        make_colour_rgb: (red, green, blue) => red | green << 8 | blue << 16,
        scr_bounty_shop_item_ensure: (...args) => { calls.push({ name: 'scr_bounty_shop_item_ensure', args }); return true; },
        scr_bounty_pouch_item_ensure: (...args) => { calls.push({ name: 'scr_bounty_pouch_item_ensure', args }); return true; },
        script_execute: (id, ...args) => {
            const name = Array.from(assets).find(entry => entry[1] === id)?.[0];
            assert.equal(typeof context[name], 'function', `missing cache hover script ${name}`);
            if (name === 'scr_bounty_cache_item_ensure') calls.push({ name, args });
            return context[name](...args);
        }
    };
    for (const name of cacheHoverNames.concat(['scr_bounty_shop_item_ensure', 'scr_bounty_pouch_item_ensure'])) asset(name);
    vm.createContext(context);
    for (const name of cacheHoverNames) {
        assert.ok(production.has(name), `production source missing ${name}`);
        vm.runInContext(translate(production.get(name)), context, { filename: name });
    }
    vm.runInContext(`function __cacheHover(owner) {\n${translate(hoverRefreshGml)}\n}`, context,
        { filename: 'production_o_hoverConsum_refresh' });
    return { context, maps, assets, calls, instance, map, hover: item => context.__cacheHover(item) };
}

check('cache hover preserves all six tiers in shop, inventory, and loot instances', () => {
    const w = cacheHoverWorld();
    const shop = w.instance('o_trade_inventory'), inventory = w.instance('o_inventory');
    const names = ['Tier I Random Cache', 'Tier II Random Cache', 'Tier III Random Cache',
        'Tier IV Random Cache', 'Tier V Random Cache', 'Artifact Random Cache'];
    for (const [object, owner] of [['o_inv_bounty_cache', shop], ['o_inv_bounty_cache', inventory],
        ['o_loot_bounty_cache', -4]]) {
        for (let level = 1; level <= 6; level++) {
            const item = w.instance(object, { owner, data: w.map(), sprite_index: 'native-slot-background' });
            assert.equal(w.context.scr_bounty_cache_item_ensure(item, level), true);
            const price = level === 6 ? 90000 : level * 2400;
            assert.equal(item.price, price, 'real price function must use the level-specific reward pool');
            for (let repeat = 0; repeat < 4; repeat++) {
                w.hover(item);
                const data = w.maps.get(item.data);
                assert.equal(data.get('bounty_cache_level'), level, `${object} tier ${level} was changed on hover`);
                assert.equal(data.get('bounty_cache_price'), price);
                assert.equal(data.get('Name'), names[level - 1]);
                assert.equal(item.name, names[level - 1]);
                assert.equal(item.base_price, price); assert.equal(item.price, price);
                if (object === 'o_loot_bounty_cache')
                    assert.equal(item.sprite_index, w.assets.get(`s_loot_bounty_cache_lv${level}`));
                else {
                    assert.equal(item.s_index, w.assets.get(`s_inv_bounty_cache_lv${level}`));
                    assert.equal(item.sprite_index, 'native-slot-background');
                }
                assert.equal(w.calls.at(-1).args.length, 1, 'cache hover must not pass an explicit level');
            }
        }
    }
});

check('saved cache maps retain tier and persisted price after instance recreation and repeated hover', () => {
    const w = cacheHoverWorld(), shop = w.instance('o_trade_inventory');
    for (let level = 1; level <= 6; level++) {
        const item = w.instance('o_inv_bounty_cache', { owner: shop, data: w.map() });
        w.context.scr_bounty_cache_item_ensure(item, level);
        const saved = w.maps.get(item.data);
        const persistedPrice = 100000 + level;
        saved.set('bounty_cache_price', persistedPrice);
        const fields = JSON.parse(JSON.stringify(Array.from(saved.entries())));
        for (const object of ['o_inv_bounty_cache', 'o_loot_bounty_cache']) {
            const recovered = w.instance(object, { owner: shop, data: w.map(fields) });
            for (let repeat = 0; repeat < 3; repeat++) w.hover(recovered);
            assert.equal(w.maps.get(recovered.data).get('bounty_cache_level'), level);
            assert.equal(w.maps.get(recovered.data).get('bounty_cache_price'), persistedPrice);
            assert.equal(recovered.price, persistedPrice);
            assert.equal(recovered.name, item.name);
            assert.equal(object === 'o_inv_bounty_cache' ? recovered.s_index : recovered.sprite_index,
                w.assets.get(`${object === 'o_inv_bounty_cache' ? 's_inv' : 's_loot'}_bounty_cache_lv${level}`));
        }
    }
});

check('hover requests collection details only for contracts and passes one argument to pouches', () => {
    const w = cacheHoverWorld();
    for (const object of ['o_inv_bounty_shop_contract', 'o_loot_bounty_shop_contract']) {
        const contract = w.instance(object);
        w.hover(contract);
        assert.equal(w.calls.at(-1).name, 'scr_bounty_shop_item_ensure');
        assert.deepEqual(Array.from(w.calls.at(-1).args), [contract, true]);
    }
    const pouch = w.instance('o_inv_bounty_moneybag');
    w.hover(pouch);
    assert.equal(w.calls.at(-1).name, 'scr_bounty_pouch_item_ensure');
    assert.deepEqual(Array.from(w.calls.at(-1).args), [pouch]);
    const count = w.calls.length;
    w.hover(-4); w.hover(w.instance('o_inventory'));
    assert.equal(w.calls.length, count);
});

check('three fixed offers; single selection; invalid choices rejected', () => {
    const w = world(); w.pouch(1);
    const menu = w.menu();
    assert.equal(w.state(), 0);
    assert.deepEqual(menu.names.filter((_, i) => i % 2 === 0),
        ['BountyRevamp_CommissionDialogue']);
    assert.equal(menu.descriptions.length, 2);
    for (const invalid of [0, 4, 1.5]) assert.equal(w.call('commission_accept', invalid), false);
    assert.equal(w.call('commission_accept', 1), true);
    assert.equal(w.call('commission_accept', 2), false);
    assert.equal(w.data.get('bounty_revamp_commission_kind'), 1);
    assert.equal(w.randomCalls(), 1);
});

check('faction matching; completion; unclaimed reward and active state survive restocks', () => {
    const w = world(); w.pouch(1); w.call('commission_accept', 1);
    const target = w.data.get('bounty_revamp_commission_faction');
    assert.equal(w.call('commission_on_kill', w.enemy('WrongFaction'), 1, false), false);
    assert.equal(w.progress(), 0);
    const enemy = w.enemy(target);
    w.call('commission_on_kill', enemy, 1, false);
    w.data.set('bounty_shop_restock_timestamp', 200);
    assert.equal(w.state(), 1); assert.equal(w.progress(), 1);
    assert.equal(w.data.get('bounty_revamp_commission_faction'), target);
    assert.equal(w.randomCalls(), 1);
    for (let i = 1; i < 8; i++) w.call('commission_on_kill', enemy, 1, false);
    assert.equal(w.state(), 2); assert.equal(w.progress(), 8);
    assert.equal(w.call('commission_on_kill', enemy, 1, false), false);
    assert.equal(w.call('commission_abandon'), false);
    w.data.set('bounty_shop_restock_timestamp', 300);
    assert.equal(w.state(), 2); assert.equal(w.progress(), 8);
    assert.equal(w.randomCalls(), 1);
    const menu = w.menu();
    assert.deepEqual(menu.names.filter((_, i) => i % 2 === 0), ['BountyRevamp_CommissionDialogue']);
});

check('one claim per batch; next batch requires a later actual stock timestamp', () => {
    const w = world(); w.pouch(1); w.call('commission_accept', 3);
    w.data.set('bounty_shop_restock_timestamp', 200);
    w.call('commission_on_kill', w.enemy('Brigand'), 1, true);
    assert.equal(w.call('commission_claim'), true);
    assert.equal(w.data.get('bounty_shop_points'), 100);
    assert.equal(w.state(), 3);
    assert.equal(w.call('commission_claim'), false);
    assert.equal(w.call('commission_accept', 1), false);
    assert.equal(w.data.get('bounty_shop_points'), 100);
    assert.equal(w.rankEvents.length, 1);
    assert.equal(w.data.get('bounty_revamp_commission_batch_timestamp'), 200);
    w.data.set('bounty_shop_restock_timestamp', 200);
    assert.equal(w.state(), 3); assert.equal(w.randomCalls(), 1);
    w.data.set('bounty_shop_restock_timestamp', 199);
    assert.equal(w.state(), 3);
    w.data.set('bounty_shop_restock_timestamp', 201);
    assert.equal(w.state(), 0); assert.equal(w.randomCalls(), 2);
    assert.equal(w.call('commission_claim'), false);
});

check('tier/boss boundaries and abandonment preserve the original offer batch', () => {
    const w = world({ points: 8500 }); w.pouch(4);
    w.call('commission_accept', 2);
    const fields = ['bounty_revamp_commission_faction', 'bounty_revamp_commission_min_tier', 'bounty_revamp_commission_batch_timestamp'];
    const before = fields.map(key => w.data.get(key));
    assert.equal(w.data.get('bounty_revamp_commission_min_tier'), 3);
    assert.equal(w.call('commission_on_kill', w.enemy('Brigand'), 2, false), false);
    assert.equal(w.call('commission_on_kill', w.enemy('Brigand'), 3, false), true);
    assert.equal(w.progress(), 1);
    assert.equal(w.call('commission_abandon'), true);
    assert.equal(w.state(), 0); assert.equal(w.progress(), 0);
    assert.deepEqual(fields.map(key => w.data.get(key)), before);
    assert.equal(w.randomCalls(), 1);
    assert.equal(w.call('commission_accept', 3), true);
    assert.equal(w.call('commission_on_kill', w.enemy('Brigand'), 5, false), false);
    assert.equal(w.call('commission_on_kill', w.enemy('Brigand'), 1, true), true);
    assert.equal(w.state(), 2);
});

check('difficulty scales all three reward amounts; point cap and rank callback', () => {
    for (const [difficulty, multiplier] of [['标准', 1], ['简单', 2], ['困难', 0.5]]) {
        for (const [kind, goal, reward] of [[1, 8, 50], [2, 10, 75], [3, 1, 100]]) {
            const w = world({ difficulty }); w.pouch(1);
            w.call('commission_accept', kind);
            const enemy = w.enemy(w.data.get('bounty_revamp_commission_faction'));
            for (let i = 0; i < goal; i++) w.call('commission_on_kill', enemy, 5, true);
            assert.equal(w.call('commission_claim'), true);
            assert.equal(w.data.get('bounty_shop_points'), reward * multiplier);
            assert.equal(w.call('commission_claim'), false);
        }
    }
    const w = world({ points: 9990, difficulty: '简单' }); w.pouch(4);
    w.call('commission_accept', 3); w.call('commission_on_kill', w.enemy('Vampire'), 5, true);
    w.call('commission_claim');
    assert.equal(w.data.get('bounty_shop_points'), 10000);
    assert.deepEqual(w.rankEvents[0].slice(1), [9990, 10000]);
});

check('ground/trade/stash actions rejected; only primitive contract fields persist', () => {
    const w = world(); w.pouch(1); w.state();
    for (const value of w.data.values()) assert.ok(['string', 'number', 'boolean'].includes(typeof value));
    const saved = JSON.parse(JSON.stringify([...w.data]));
    w.data.clear(); for (const [key, value] of saved) w.data.set(key, value);
    assert.equal(w.state(), 0); assert.equal(w.randomCalls(), 1);
    w.contract.owner = w.instance('o_stash');
    assert.equal(w.call('commission_accept', 1), false); assert.equal(w.menu().names.length, 0);
    w.contract.owner = w.inventory;
    w.contract.object_index = w.assets.get('o_loot_bounty_shop_contract');
    assert.equal(w.call('commission_accept', 1), false); assert.equal(w.menu().names.length, 0);
    w.contract.object_index = w.assets.get('o_inv_bounty_shop_contract');
    w.instance('o_trade_inventory');
    assert.equal(w.call('commission_accept', 1), false); assert.equal(w.menu().names.length, 0);
});

check('one qualified kill with multiple level-four pouches advances pity only once', () => {
    const w = world(); w.pouch(4); w.pouch(4);
    assert.equal(w.call('blueprint_on_kill'), true);
    assert.equal(w.kills(), 1); assert.equal(w.ensureCalls(), 2);
    assert.equal(w.containerAttempts.length, 0); assert.equal(w.delivered(), false);
});

check('level-three pouches, treasure baskets, nested and destroyed pouches do not qualify', () => {
    const w = world(); w.pouch(3); w.pouch(4, 0, w.inventory, 'o_inv_bounty_basket');
    const nestedOwner = w.instance('o_inv_backpack', { owner: w.inventory, data: w.map() });
    w.pouch(4, 1, nestedOwner); w.pouch(4).slotDestroyed = true;
    assert.equal(w.call('blueprint_on_kill'), false);
    assert.equal(w.kills(), 0); assert.equal(w.containerAttempts.length, 0);
});

check('pity threshold, full-pouch retry, single delivery and no repeated full notification', () => {
    const w = world(); const first = w.pouch(4), second = w.pouch(4);
    w.call('blueprint_ensure'); w.data.set('bounty_revamp_blueprint_kills', 298);
    w.call('blueprint_on_kill'); assert.equal(w.kills(), 299); assert.equal(w.containerAttempts.length, 0);
    w.call('blueprint_on_kill'); assert.equal(w.kills(), 300);
    assert.equal(w.containerAttempts.length, 2); assert.equal(w.delivered(), false);
    assert.equal(w.logs.length, 1); assert.equal(w.data.get('bounty_revamp_blueprint_full_notified'), true);
    w.call('blueprint_on_kill'); assert.equal(w.kills(), 300);
    assert.equal(w.containerAttempts.length, 4); assert.equal(w.logs.length, 1);
    second.capacity = 1;
    w.call('blueprint_on_kill');
    assert.equal(w.kills(), 300); assert.equal(w.delivered(), true);
    assert.equal(w.containerAttempts.length, 6); assert.equal(w.containerAttempts.at(-2), first);
    assert.equal(w.containerAttempts.at(-1), second); assert.equal(second.capacity, 0);
    assert.equal(w.logs.length, 2);
    assert.equal(w.call('blueprint_on_kill'), false); assert.equal(w.containerAttempts.length, 6);
});

check('actual ownership scan ignores merchant/world recipes; nested owned recipes pause progress', () => {
    const w = world(); w.pouch(4);
    w.call('blueprint_ensure'); w.data.set('bounty_revamp_blueprint_kills', 200);
    const stash = w.instance('o_stash');
    w.instance('o_inv_recipe_bounty_basket_recipe', { owner: stash, data: w.map() });
    assert.equal(w.call('blueprint_on_kill'), true); assert.equal(w.kills(), 201);
    const backpack = w.pouch(1, 0, w.inventory, 'o_inv_backpack');
    const innerData = w.map([['lootList', w.list([w.list(['o_inv_recipe_bounty_basket_recipe', w.map()])])]]);
    const saved = w.structs.get(w.structs.get(backpack.data).get('lootList'));
    saved.push(w.list(['o_inv_backpack', innerData]));
    assert.equal(w.call('blueprint_on_kill'), false); assert.equal(w.kills(), 201);
    assert.equal(w.delivered(), false);
    saved.length = 0;
    assert.equal(w.call('blueprint_on_kill'), true); assert.equal(w.kills(), 202);
    w.attributes.set('recipesConsumsOpened', w.list(['bounty_basket_recipe']));
    assert.equal(w.call('blueprint_on_kill'), false); assert.equal(w.kills(), 202);
    assert.equal(w.delivered(), true); assert.match(w.call('blueprint_summary'), /已学会/);
});

check('schematic summary shows progress, pending delivery, ownership and delivered status', () => {
    const w = world(); const pouch = w.pouch(4);
    w.call('blueprint_ensure');
    for (const kills of [0, 42, 299]) {
        w.data.set('bounty_revamp_blueprint_kills', kills);
        assert.equal(w.call('blueprint_summary'), `~y~图纸保障~/~：${kills}/300`);
    }
    w.data.set('bounty_revamp_blueprint_kills', 300);
    assert.equal(w.call('blueprint_summary'), '~y~图纸保障~/~：待交付（钱袋空间不足）');
    w.call('blueprint_on_kill');
    assert.equal(w.delivered(), false);
    const pending = w.call('blueprint_summary');
    assert.equal(pending, '~y~图纸保障~/~：待交付（钱袋空间不足）');
    w.context.global.language = 0;
    assert.equal(w.call('blueprint_summary'), '~y~Schematic Guarantee~/~: Delivery pending (pouches full)');
    w.context.global.language = 3;
    const owned = w.instance('o_inv_recipe_bounty_basket_recipe', { owner: w.inventory, data: w.map() });
    assert.equal(w.call('blueprint_summary'), '~y~图纸保障~/~：图纸已持有');
    assert.equal(w.delivered(), false);
    owned.alive = false;
    assert.equal(w.call('blueprint_summary'), pending);
    pouch.capacity = 1;
    w.call('blueprint_on_kill');
    assert.equal(w.delivered(), true);
    assert.equal(w.call('blueprint_summary'), '~y~图纸保障~/~：已交付');
    assert.equal(w.data.get('bounty_revamp_blueprint_full_notified'), false);
});

check('early random delivery terminates pity; failed native add preserves pending state', () => {
    const early = world(); early.pouch(4); early.call('blueprint_ensure');
    early.data.set('bounty_revamp_blueprint_kills', 42);
    assert.equal(early.call('blueprint_mark_delivered'), true);
    assert.equal(early.call('blueprint_on_kill'), false); assert.equal(early.kills(), 42);
    const failed = world(); const pouch = failed.pouch(4, 1); pouch.rejectAdd = true;
    failed.call('blueprint_ensure'); failed.data.set('bounty_revamp_blueprint_kills', 299);
    failed.call('blueprint_on_kill'); assert.equal(failed.kills(), 300); assert.equal(failed.delivered(), false);
    pouch.rejectAdd = false;
    failed.call('blueprint_on_kill'); assert.equal(failed.delivered(), true); assert.equal(pouch.capacity, 0);
});

check('kill eligibility without a contract; summon throttle still works at maximum reputation', () => {
    const w = world({ points: 10000 });
    const qualify = w.context.scr_bounty_revamp_kill_qualifies;
    assert.equal(qualify(-4, false), true);
    assert.equal(qualify(-4, true), false);
    assert.equal(w.call('kill_qualifies', true), true);
    assert.equal(w.data.get('bounty_shop_points'), 10000);
    assert.equal(w.call('kill_qualifies', true), false);
    assert.equal(w.logs.length, 1);
    assert.equal(w.call('kill_qualifies', true), false);
    assert.equal(w.call('kill_qualifies', false), true);
    assert.equal(w.logs.length, 1);
    w.setTimestamp(119);
    assert.equal(w.call('kill_qualifies', true), false);
    assert.equal(w.logs.length, 1);
    w.setTimestamp(120);
    assert.equal(w.call('kill_qualifies', true), true);
    assert.equal(w.call('kill_qualifies', true), false);
    assert.equal(w.logs.length, 2);
});

check('actual rank boundaries and difficulty probability clamping', () => {
    const w = world();
    const rank = w.context.scr_bounty_shop_get_rank;
    assert.equal(rank(-1), 0);
    assert.equal(rank(0), 0);
    for (const [threshold, expected] of [[500, 1], [1500, 2], [3000, 3], [5000, 4], [7000, 5], [8500, 6], [10000, 7]]) {
        assert.equal(rank(threshold - 0.01), expected - 1);
        assert.equal(rank(threshold), expected);
    }
    assert.equal(rank(20000), 7);
    const chance = w.context.scr_bounty_get_chance;
    const multiplier = w.context.scr_bounty_get_difficulty_multiplier;
    for (const [difficulty, expected, base, result] of [
        ['标准', 1, 0.06, 0.06], ['简单', 2, 0.12, 0.24], ['困难', 0.5, 0.42, 0.21],
        ['简单', 2, 0.8, 1], ['困难', 0.5, 0.8, 0.4], ['0', 1, 0.12, 0.12], [0, 1, 0.12, 0.12]
    ]) {
        w.context.global.bounty_difficulty = difficulty;
        assert.equal(multiplier(), expected);
        assert.equal(chance(base), result);
        assert.equal(chance(-0.5), 0);
        assert.equal(chance(3), 1);
    }
    delete w.context.global.bounty_difficulty;
    assert.equal(multiplier(), 1); assert.equal(chance(0.12), 0.12);
});

check('commission bosses use explicit enemy categories, independent of experience', () => {
    const w = world(); w.pouch(1); w.call('commission_accept', 3);
    const classify = w.context.scr_bounty_revamp_is_commission_boss;
    const fighter = w.instance('o_enemy', { mob_category1: 'Fighter', isBoss: false, isMiniboss: false, gain_xp: 10000, XP: 10000 });
    assert.equal(classify(fighter), false);
    assert.equal(w.call('commission_on_kill', fighter, 5, classify(fighter)), false);
    assert.equal(w.progress(), 0);
    assert.equal(w.state(), 1);
    for (const fields of [
        { mob_category1: 'Fighter', isBoss: true, isMiniboss: false, XP: 1 },
        { mob_category1: 'Boss', isMiniboss: false, XP: 1 },
        { mob_category1: 'Cave Boss', isMiniboss: false, XP: 1 },
        { mob_category1: 'Fighter', isMiniboss: true, XP: 1 }
    ]) assert.equal(classify(w.instance('o_enemy', fields)), true);
    const boss = w.instance('o_enemy', { mob_category1: 'Boss', isMiniboss: false, XP: 1 });
    assert.equal(w.call('commission_on_kill', boss, 1, classify(boss)), true);
    assert.equal(w.progress(), 1);
    assert.equal(w.state(), 2);
});

check('full notices share a 30-second limit within each pouch, with independent pouch timers', () => {
    const w = world(); const first = w.pouch(4), second = w.pouch(4);
    const allow = w.context.scr_bounty_revamp_allow_full_notice;
    assert.equal(allow(first), true);
    assert.equal(allow(first), false);
    w.setRealTime(29999);
    assert.equal(allow(first), false);
    assert.equal(allow(second), true);
    assert.equal(allow(second), false);
    w.setRealTime(30001);
    assert.equal(allow(first), true);
    assert.equal(allow(first), false);
    assert.equal(allow(second), false);
    w.setRealTime(60000);
    assert.equal(allow(second), true);
    assert.equal(allow(first), false);
});

check('commission click opens the native dialogue with the carried contract and completes a manual turn-in', () => {
    const w = world(); w.pouch(1);
    const open = () => w.context.scr_bounty_revamp_commission_dialogue_open(w.contract);
    assert.equal(open(), false, 'dialogue data must be ready before starting');
    assert.equal(w.nativeDialogueStarts.length, 0);
    w.context.global.__dialogue_flow_data = {};
    assert.equal(open(), true);
    const start = w.nativeDialogueStarts[0];
    assert.equal(start.root, 'bounty_revamp_guild_commissions');
    assert.equal(start.variables.bounty_contract, w.contract);
    assert.equal(start.owner, w.player);
    assert.equal(start.dialogue.Variables, start.variables);
    assert.equal(w.context.global.__dialogue_flow_data[start.root].Variables, start.variables);
    assert.equal(start.dialogue.owner, w.assets.get('o_player'));
    assert.equal(start.dialogue.Monologue, false);
    const assertNodes = dialogue => {
        for (const [node, targets] of Object.entries(dialogue.Fragments)) {
            for (const target of Array.isArray(targets) ? targets : [targets])
                assert.ok(target === '@dialogue_end' || Object.hasOwn(dialogue.Fragments, target),
                    `${node} references missing fragment ${target}`);
        }
        for (const node of Object.keys(dialogue.Speakers)) {
            assert.equal(typeof dialogue.Strings[node], 'string', `missing text for ${node}`);
            assert.equal(dialogue.Specs[node].generic, true, `missing repeatable flag for ${node}`);
        }
        for (const [node, script] of Object.entries(dialogue.Scripts)) {
            assert.equal(typeof w.context[script], 'function', `missing action function ${script}`);
            assert.equal(dialogue.Specs[node].action, true, `missing action flag for ${node}`);
        }
    };
    assertNodes(start.dialogue);
    assert.equal(w.state(), 0, 'opening the offers must not accept a commission');
    assert.equal(w.context.scr_bounty_revamp_commission_dialogue_accept1(), 1);
    assert.equal(w.state(), 1);
    start.result.alive = false;
    const enemy = w.enemy(w.data.get('bounty_revamp_commission_faction'));
    for (let i = 0; i < 8; i++) w.call('commission_on_kill', enemy, 1, false);
    assert.equal(w.state(), 2);
    assert.equal(w.data.get('bounty_shop_points'), 0, 'completion must wait for manual turn-in');
    assert.equal(open(), true);
    const ready = w.nativeDialogueStarts[1].dialogue;
    assertNodes(ready);
    assert.ok(ready.Fragments.bounty_revamp_commission_main.includes('bounty_revamp_commission_claim_pc'));
    assert.equal(w.context.scr_bounty_revamp_commission_dialogue_claim(), 1);
    assert.equal(w.data.get('bounty_shop_points'), 50);
    assert.equal(w.context.scr_bounty_revamp_commission_dialogue_claim(), 0);
    assert.equal(w.data.get('bounty_shop_points'), 50);
});

check('commission click rejects missing contracts and blocked native UI before starting dialogue', () => {
    const w = world(); w.pouch(1);
    w.context.global.__dialogue_flow_data = {};
    const open = value => w.context.scr_bounty_revamp_commission_dialogue_open(value);
    for (const value of [w.context.noone, undefined, 'invalid', {}]) assert.equal(open(value), false);
    w.contract.alive = false;
    assert.equal(open(w.contract), false);
    w.contract.alive = true;
    w.contract.owner = w.instance('o_stash');
    assert.equal(open(w.contract), false);
    w.contract.owner = w.inventory;
    w.player.in_battle = 1;
    assert.equal(open(w.contract), false);
    w.player.in_battle = 0;
    for (const name of ['o_dialogue', 'o_trade_inventory', 'o_stash_inventory', 'o_ingame_menu_button', 'o_craftingMenu']) {
        const blocking = w.instance(name);
        assert.equal(open(w.contract), false);
        blocking.alive = false;
    }
    assert.equal(w.nativeDialogueStarts.length, 0);
    assert.equal(open(w.contract), true);
    assert.equal(w.nativeDialogueStarts.length, 1);
});

check('story dialogue offers require confirmation and retain production reward amounts', () => {
    for (const [difficulty, multiplier] of [['标准', 1], ['简单', 2], ['困难', 0.5]]) {
        const w = world({ difficulty }); w.pouch(1);
        const dialogue = w.context.scr_bounty_revamp_commission_dialogue_context({ bounty_contract: w.contract });
        assert.equal(dialogue.RootFragment, 'bounty_revamp_guild_commissions');
        assert.equal(w.state(), 0);
        for (const [kind, reward] of [[1, 50], [2, 75], [3, 100]]) {
            const details = dialogue.Strings[`bounty_revamp_commission_details${kind}`];
            assert.ok(details.includes(`${reward * multiplier} 赏金点数`));
            const action = `instruction_bounty_revamp_commission_accept${kind}`;
            assert.equal(dialogue.Scripts[action], `scr_bounty_revamp_commission_dialogue_accept${kind}`);
            assert.equal(dialogue.Specs[action].action, true);
        }
        w.context.global.dialogue_current = dialogue;
        assert.equal(w.context.scr_bounty_revamp_commission_dialogue_accept2(), 1);
        assert.equal(w.data.get('bounty_revamp_commission_kind'), 2);
        assert.equal(w.context.scr_bounty_revamp_commission_dialogue_accept3(), 0);
    }
});

check('stale story actions reject missing contracts, combat, unrelated roots and merchant interfaces', () => {
    const w = world(); w.pouch(1);
    const dialogue = w.context.scr_bounty_revamp_commission_dialogue_context({ bounty_contract: w.contract });
    w.context.global.dialogue_current = dialogue;
    const accept = () => w.context.scr_bounty_revamp_commission_dialogue_accept1();
    w.contract.owner = w.instance('o_stash');
    assert.equal(accept(), 0); assert.equal(w.state(), 0);
    w.contract.owner = w.inventory; w.player.in_battle = 1;
    assert.equal(accept(), 0); assert.equal(w.state(), 0);
    w.player.in_battle = 0;
    for (const name of ['o_trade_inventory', 'o_stash_inventory', 'o_ingame_menu_button', 'o_craftingMenu']) {
        const blocking = w.instance(name);
        assert.equal(accept(), 0); assert.equal(w.state(), 0);
        blocking.alive = false;
    }
    dialogue.RootFragment = 'another_mod';
    assert.equal(accept(), 0);
    dialogue.RootFragment = 'bounty_revamp_guild_commissions';
    w.contract.alive = false;
    assert.equal(accept(), 0);
    w.contract.alive = true;
    assert.equal(w.context.scr_bounty_revamp_commission_dialogue_action('scr_bounty_revamp_rank_up'), 0);
    assert.equal(accept(), 1);
});

const questId = 'bounty_revamp_commission';
const objectiveId = 'bounty_revamp_commission_objective';
const returnId = 'bounty_revamp_commission_return';
function quest(w) {
    return w.structs.get(w.structs.get(w.context.global.questsDataMap).get(questId));
}
function journalList(w, key) {
    return w.structs.get(w.structs.get(w.context.global.journalDataMap).get(key));
}
function sync(w, contract = w.contract) {
    return w.context.scr_bounty_revamp_commission_journal_sync(contract);
}
function serializedFields(fields) {
    for (const value of fields.values()) assert.ok(['string', 'number', 'boolean'].includes(typeof value));
    return JSON.parse(JSON.stringify([...fields]));
}

check('fixed commission rewards match previews, native journal and turn-in for every faction, tier and difficulty', () => {
    const offers = [];
    for (const [kind, goal, reward] of [[1, 8, 50], [2, 10, 75], [3, 1, 100]])
        for (const faction of ['Brigand', 'Proselyte', 'Vampire'])
            for (const tier of [1, 2, 3])
                offers.push({ kind, faction, tier, goal, reward });
    for (const [difficulty, multiplier] of [['标准', 1], ['简单', 2], ['困难', 0.5]]) {
        for (const offer of offers) {
            const w = world({ difficulty }); w.pouch(1); w.state();
            w.data.set('bounty_revamp_commission_faction', offer.faction);
            w.data.set('bounty_revamp_commission_min_tier', offer.tier);
            const amount = offer.reward * multiplier;
            const buildDialogue = () => w.context.scr_bounty_revamp_commission_dialogue_context({ bounty_contract: w.contract });
            const preview = buildDialogue();
            assert.ok(preview.Strings[`bounty_revamp_commission_details${offer.kind}`].includes(`${amount} 赏金点数`));
            assert.equal(w.state(), 0, 'a reward preview must leave the offer unaccepted');
            w.context.global.dialogue_current = preview;
            assert.equal(w.context[`scr_bounty_revamp_commission_dialogue_accept${offer.kind}`](), 1);
            assert.equal(w.data.get('bounty_revamp_commission_reward'), offer.reward);
            assert.equal(w.data.get('bounty_revamp_commission_goal'), offer.goal);
            assert.equal(w.character.get('bounty_revamp_journal_reward'), amount);
            assert.ok(w.context.questText('bounty_revamp_commission_description').includes(`报酬：${amount}赏金点数`));
            assert.ok(buildDialogue().Strings.bounty_revamp_commission_main.includes(`${amount} 赏金点数`));
            const enemy = w.enemy(offer.faction);
            for (let i = 0; i < offer.goal; i++)
                assert.equal(w.call('commission_on_kill', enemy, offer.tier, offer.kind === 3), true);
            assert.equal(w.state(), 2);
            assert.equal(w.character.get('bounty_revamp_journal_reward'), amount);
            assert.equal(w.data.get('bounty_shop_points'), 0, 'earned rewards require manual turn-in');
            const ready = buildDialogue();
            assert.ok(ready.Strings.bounty_revamp_commission_main.includes(`${amount} 赏金点数`));
            w.context.global.dialogue_current = ready;
            assert.equal(w.context.scr_bounty_revamp_commission_dialogue_claim(), 1);
            assert.equal(w.data.get('bounty_shop_points'), amount);
            assert.equal(w.character.get('bounty_revamp_journal_reward'), amount);
            assert.equal(w.context.scr_bounty_revamp_commission_dialogue_claim(), 0);
            assert.equal(w.data.get('bounty_shop_points'), amount, 'the fixed reward must be paid only once');
        }
    }
});

check('fixed reward calculation does not read target faction or tier and rejects invalid kinds', () => {
    const w = world(); w.state();
    w.data.delete('bounty_revamp_commission_faction');
    w.data.delete('bounty_revamp_commission_min_tier');
    for (const [kind, reward] of [[1, 50], [2, 75], [3, 100]])
        assert.equal(w.call('commission_base_reward', kind), reward);
    for (const kind of [-1, 0, 1.5, 4, 99])
        assert.equal(w.call('commission_base_reward', kind), 0);
});

check('accepted rewards stay locked through rank, pouch and restock changes until the next batch', () => {
    for (const [kind, goal, reward] of [[1, 8, 50], [2, 10, 75], [3, 1, 100]]) {
        const w = world(); const pouch = w.pouch(1); w.state();
        w.data.set('bounty_revamp_commission_faction', 'Proselyte');
        w.data.set('bounty_revamp_commission_min_tier', 2);
        assert.equal(w.call('commission_accept', kind), true);
        const keys = ['faction', 'min_tier', 'goal', 'reward', 'batch_timestamp'];
        const accepted = keys.map(key => w.data.get(`bounty_revamp_commission_${key}`));
        w.structs.get(pouch.data).set('bp_level', 6);
        w.data.set('bounty_shop_points', 6000);
        w.data.set('bounty_shop_restock_timestamp', 200);
        assert.equal(w.state(), 1);
        assert.equal(sync(w), true);
        assert.deepEqual(keys.map(key => w.data.get(`bounty_revamp_commission_${key}`)), accepted);
        assert.equal(w.character.get('bounty_revamp_journal_reward'), reward);
        const enemy = w.enemy('Proselyte');
        for (let i = 0; i < goal; i++)
            assert.equal(w.call('commission_on_kill', enemy, 2, kind === 3), true);
        w.data.set('bounty_shop_restock_timestamp', 300);
        assert.equal(w.state(), 2);
        assert.equal(sync(w), true);
        assert.deepEqual(keys.map(key => w.data.get(`bounty_revamp_commission_${key}`)), accepted);
        const ready = w.context.scr_bounty_revamp_commission_dialogue_context({ bounty_contract: w.contract });
        assert.ok(ready.Strings.bounty_revamp_commission_main.includes(`${reward} 赏金点数`));
        assert.equal(w.call('commission_claim'), true);
        assert.equal(w.data.get('bounty_shop_points'), 6000 + reward);
        assert.equal(w.state(), 3);
        w.data.set('bounty_shop_restock_timestamp', 301);
        assert.equal(w.state(), 0);
        assert.equal(w.data.get('bounty_revamp_commission_min_tier'), 3);
        assert.equal(w.call('commission_accept', 2), true);
        assert.equal(w.data.get('bounty_revamp_commission_reward'), 75);
    }
});

check('old high-tier active and ready commissions preserve their saved 75-point reward', () => {
    for (const [difficulty, multiplier] of [['标准', 1], ['简单', 2], ['困难', 0.5]]) {
        for (const [oldState, progress] of [[1, 4], [2, 10]]) {
            const w = world({ difficulty }); w.pouch(3); w.state();
            for (const [key, value] of [['state', oldState], ['kind', 2], ['progress', progress],
                ['goal', 10], ['reward', 75], ['min_tier', 3]])
                w.data.set(`bounty_revamp_commission_${key}`, value);
            const saved = serializedFields(w.data);
            w.data.clear(); for (const [key, value] of saved) w.data.set(key, value);
            assert.ok(!w.data.has('bounty_revamp_commission_round'));
            assert.equal(sync(w), true);
            assert.equal(w.state(), oldState);
            assert.equal(w.data.get('bounty_revamp_commission_reward'), 75);
            assert.equal(w.character.get('bounty_revamp_journal_reward'), 75 * multiplier);
            const dialogue = w.context.scr_bounty_revamp_commission_dialogue_context({ bounty_contract: w.contract });
            assert.ok(dialogue.Strings.bounty_revamp_commission_main.includes(`${75 * multiplier} 赏金点数`));
            if (oldState === 1) {
                const enemy = w.enemy('Brigand');
                for (let i = progress; i < 10; i++)
                    assert.equal(w.call('commission_on_kill', enemy, 3, false), true);
            }
            assert.equal(w.call('commission_claim'), true);
            assert.equal(w.data.get('bounty_shop_points'), 75 * multiplier);
        }
    }
});

check('previous scaled-reward active and ready commissions preserve their saved 125 or 175 points', () => {
    for (const [difficulty, multiplier] of [['标准', 1], ['简单', 2], ['困难', 0.5]]) {
        for (const [tier, reward] of [[2, 125], [3, 175]]) {
            for (const [oldState, progress] of [[1, 4], [2, 10]]) {
                const w = world({ difficulty }); w.pouch(tier); w.state();
                for (const [key, value] of [['state', oldState], ['kind', 2], ['progress', progress],
                    ['goal', 10], ['reward', reward], ['min_tier', tier], ['round', 7]])
                    w.data.set(`bounty_revamp_commission_${key}`, value);
                const saved = serializedFields(w.data);
                w.data.clear(); for (const [key, value] of saved) w.data.set(key, value);
                assert.equal(sync(w), true);
                assert.equal(w.state(), oldState);
                assert.equal(w.data.get('bounty_revamp_commission_reward'), reward);
                assert.equal(w.character.get('bounty_revamp_journal_reward'), reward * multiplier);
                const dialogue = w.context.scr_bounty_revamp_commission_dialogue_context({ bounty_contract: w.contract });
                assert.ok(dialogue.Strings.bounty_revamp_commission_main.includes(`${reward * multiplier} 赏金点数`));
                if (oldState === 1) {
                    const enemy = w.enemy('Brigand');
                    for (let i = progress; i < 10; i++)
                        assert.equal(w.call('commission_on_kill', enemy, tier, false), true);
                }
                assert.equal(w.call('commission_claim'), true);
                assert.equal(w.data.get('bounty_shop_points'), reward * multiplier);
                assert.equal(w.call('commission_claim'), false);
                w.data.set('bounty_shop_restock_timestamp', 101);
                assert.equal(w.state(), 0);
                assert.equal(w.call('commission_accept', 2), true);
                assert.equal(w.data.get('bounty_revamp_commission_reward'), 75);
            }
        }
    }
});

check('accepted commissions enter the native journal and move to completed only after one claim', () => {
    const w = world(); w.pouch(1);
    assert.equal(w.call('commission_accept', 1), true);
    assert.deepEqual(journalList(w, 'questsList'), [questId]);
    assert.equal(w.context.scr_quest_get_progress(questId, objectiveId), 0);
    assert.equal(w.context.scr_quest_get_progress(questId, returnId), -1);
    assert.equal(w.character.get('bounty_revamp_journal_state'), 1);
    const enemy = w.enemy(w.data.get('bounty_revamp_commission_faction'));
    for (let i = 0; i < 8; i++) assert.equal(w.call('commission_on_kill', enemy, 1, false), true);
    assert.equal(w.context.scr_quest_get_progress(questId, objectiveId), 8);
    assert.equal(w.context.scr_quest_get_progress(questId, returnId), 0);
    assert.equal(quest(w).get('isComplete'), 0);
    assert.equal(journalList(w, 'tasksCompletedList').length, 0);
    assert.equal(w.call('commission_claim'), true);
    assert.equal(w.context.scr_quest_get_progress(questId, returnId), 1);
    assert.equal(quest(w).get('isComplete'), 1);
    assert.deepEqual(journalList(w, 'questsList'), []);
    assert.deepEqual(journalList(w, 'tasksCompletedList'), [questId]);
    assert.equal(w.call('commission_claim'), false);
    sync(w); sync(w);
    assert.equal(w.data.get('bounty_shop_points'), 50);
    assert.equal(w.stats.get('questsCompleted'), 1);
});

check('stored, grounded, destroyed and absent contracts pause the journal and reject rewards safely', () => {
    const w = world(); w.pouch(1); w.call('commission_accept', 2);
    const enemy = w.enemy('Brigand'); w.call('commission_on_kill', enemy, 1, false);
    for (const missing of ['stash', 'ground', 'destroyed', 'invalid-data']) {
        const dataHandle = w.contract.data;
        if (missing === 'stash') w.contract.owner = w.instance('o_stash');
        if (missing === 'ground') w.contract.object_index = w.assets.get('o_loot_bounty_shop_contract');
        if (missing === 'destroyed') w.contract.alive = false;
        if (missing === 'invalid-data') w.contract.data = -4;
        assert.equal(sync(w, -4), true);
        assert.equal(w.character.get('bounty_revamp_journal_paused'), true);
        assert.equal(w.character.get('bounty_revamp_journal_progress'), 1);
        assert.equal(w.context.scr_quest_get_progress(questId, objectiveId), 1);
        assert.match(w.context.questText('bounty_revamp_commission_description'), /委托暂缓/);
        assert.equal(w.call('commission_on_kill', enemy, 5, false), false);
        assert.equal(w.call('commission_claim'), false);
        assert.equal(w.context.scr_bounty_revamp_commission_on_kill(-4, enemy, 5, true), false);
        assert.equal(w.context.scr_bounty_revamp_commission_claim(-4), false);
        w.contract.data = dataHandle;
        w.contract.alive = true;
        w.contract.owner = w.inventory;
        w.contract.object_index = w.assets.get('o_inv_bounty_shop_contract');
        assert.equal(sync(w), true);
        assert.equal(w.character.get('bounty_revamp_journal_paused'), false);
        assert.equal(w.progress(), 1);
    }
    w.player.alive = false;
    assert.equal(w.context.scr_bounty_revamp_commission_journal_tick(), false);
    w.player.alive = true;
    assert.equal(w.context.scr_bounty_revamp_commission_journal_tick(), true);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_tick(), false);
    w.setRealTime(1000);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_tick(), true);
});

check('saved primitive fields survive a new contract instance and resume the existing hunt', () => {
    const w = world(); w.pouch(1); w.call('commission_accept', 2);
    w.call('commission_on_kill', w.enemy('Brigand'), 1, false);
    const savedContract = serializedFields(w.data), savedCharacter = serializedFields(w.character);
    const previousRound = w.data.get('bounty_revamp_commission_round');
    w.contract.alive = false;
    assert.equal(sync(w, -4), true);
    assert.equal(w.character.get('bounty_revamp_journal_paused'), true);
    w.character.clear(); for (const [key, value] of savedCharacter) w.character.set(key, value);
    const recovered = w.instance('o_inv_bounty_shop_contract', { owner: w.inventory, data: w.map(savedContract) });
    assert.equal(sync(w, recovered), true);
    assert.equal(w.character.get('bounty_revamp_journal_paused'), false);
    assert.equal(w.character.get('bounty_revamp_journal_round'), previousRound);
    assert.equal(w.context.scr_bounty_revamp_commission_on_kill(recovered, w.enemy('Brigand'), 1, false), true);
    assert.equal(w.context.scr_quest_get_progress(questId, objectiveId), 2);
    assert.equal(w.context.scr_bounty_revamp_commission_on_kill(w.contract, w.enemy('Brigand'), 5, true), false);
});

check('abandoning without the contract cancels its saved round and allows a fresh same-batch acceptance', () => {
    const w = world(); w.pouch(1); w.call('commission_accept', 2);
    w.call('commission_on_kill', w.enemy('Brigand'), 1, false);
    const savedContract = serializedFields(w.data);
    const oldRound = w.data.get('bounty_revamp_commission_round');
    const batch = w.data.get('bounty_revamp_commission_batch_timestamp');
    w.contract.alive = false; sync(w, -4);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_abandon(), true);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_abandon(), false);
    assert.deepEqual(journalList(w, 'questsList'), []);
    assert.deepEqual(journalList(w, 'tasksFailedList'), []);
    const characterSaved = serializedFields(w.character);
    w.character.clear(); for (const [key, value] of characterSaved) w.character.set(key, value);
    const recovered = w.instance('o_inv_bounty_shop_contract', { owner: w.inventory, data: w.map(savedContract) });
    const recoveredData = w.structs.get(recovered.data);
    assert.equal(sync(w, recovered), true);
    assert.equal(recoveredData.get('bounty_revamp_commission_state'), 0);
    assert.equal(recoveredData.get('bounty_revamp_commission_progress'), 0);
    assert.equal(recoveredData.get('bounty_revamp_commission_reward'), 0);
    assert.equal(w.context.scr_bounty_revamp_commission_claim(recovered), false);
    assert.equal(w.context.scr_bounty_revamp_commission_accept(recovered, 2), true);
    assert.ok(recoveredData.get('bounty_revamp_commission_round') > oldRound);
    assert.equal(recoveredData.get('bounty_revamp_commission_batch_timestamp'), batch);
    assert.equal(w.context.scr_bounty_revamp_commission_on_kill(recovered, w.enemy('Brigand'), 1, false), true);
    assert.equal(w.context.scr_quest_get_progress(questId, objectiveId), 1);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_apply_cancel(recovered), false);
});

check('completed but unclaimed commissions can be discarded after loss without awarding points', () => {
    const w = world(); w.pouch(1); w.call('commission_accept', 3);
    w.call('commission_on_kill', w.enemy('Brigand'), 1, true);
    assert.equal(w.state(), 2);
    w.contract.owner = w.instance('o_stash'); sync(w, -4);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_abandon(), true);
    assert.equal(w.data.get('bounty_shop_points'), 0);
    w.contract.owner = w.inventory; sync(w);
    assert.equal(w.state(), 0);
    assert.equal(w.progress(), 0);
    assert.equal(w.call('commission_claim'), false);
    assert.equal(w.data.get('bounty_shop_points'), 0);
    assert.equal(w.rankEvents.length, 0);
});

check('old active and completed saves migrate their progress while keeping one reusable quest map', () => {
    for (const [oldState, progress] of [[1, 4], [2, 8]]) {
        const w = world(); w.pouch(1); w.state();
        for (const [key, value] of [['state', oldState], ['kind', 1], ['progress', progress], ['goal', 8], ['reward', 50]])
            w.data.set(`bounty_revamp_commission_${key}`, value);
        assert.ok(!w.data.has('bounty_revamp_commission_round'));
        assert.equal(sync(w), true);
        assert.equal(w.progress(), progress);
        assert.equal(w.state(), oldState);
        assert.ok(w.data.get('bounty_revamp_commission_round') > 0);
        assert.equal(w.context.scr_quest_get_progress(questId, objectiveId), progress);
        const questMap = quest(w), tasksHandle = questMap.get('Tasks');
        if (oldState === 1) {
            const enemy = w.enemy(w.data.get('bounty_revamp_commission_faction'));
            for (let i = progress; i < 8; i++) w.call('commission_on_kill', enemy, 1, false);
        }
        assert.equal(w.call('commission_claim'), true);
        for (let round = 1; round <= 4; round++) {
            w.data.set('bounty_shop_restock_timestamp', 100 + round);
            assert.equal(w.state(), 0);
            assert.equal(w.call('commission_accept', 3), true);
            assert.equal(quest(w), questMap);
            assert.equal(quest(w).get('Tasks'), tasksHandle);
            assert.deepEqual(journalList(w, 'tasksCompletedList'), []);
            w.call('commission_on_kill', w.enemy('Brigand'), 1, true);
            assert.equal(w.call('commission_claim'), true);
            assert.deepEqual(journalList(w, 'tasksCompletedList'), [questId]);
            assert.deepEqual(journalList(w, 'tasksFailedList'), []);
        }
        assert.equal(w.structs.get(w.context.global.questsDataMap).size, 1);
    }
});

check('missing global maps and early menu ticks fail safely without mutating the contract', () => {
    for (const key of ['characterDataMap', 'questsDataMap', 'journalDataMap']) {
        const w = world();
        delete w.context.global[key];
        assert.equal(w.context.scr_bounty_revamp_commission_journal_ensure(), false);
        assert.equal(w.context.scr_bounty_revamp_commission_journal_render(), false);
        assert.equal(w.context.scr_bounty_revamp_commission_journal_begin(-4), false);
        assert.equal(w.context.scr_bounty_revamp_commission_journal_apply_cancel(-4), false);
    }
    const w = world(); w.call('commission_accept', 3);
    w.inventory.alive = false;
    assert.equal(w.context.scr_bounty_revamp_commission_journal_tick(), false);
    assert.equal(sync(w, -4), false);
    assert.equal(w.progress(), 0);
});

check('reset clears only bounty diary references and preserves queued unrelated tasks', () => {
    const w = world({ diaryEvents: true }); w.call('commission_accept', 2);
    const questHandle = w.structs.get(w.context.global.questsDataMap).get(questId);
    const otherHandle = w.map([['Name', 'another_mod_quest']]);
    const own = w.diary({ map: questHandle, mapNext: questHandle, quest: true,
        hasNext: true, questNext: true, newestNext: true });
    const ownWithOtherQueued = w.diary({ map: questHandle, mapNext: otherHandle, quest: true,
        hasNext: true, questNext: true, newestNext: true });
    const otherWithOwnQueued = w.diary({ map: otherHandle, mapNext: questHandle, quest: true,
        hasNext: true, questNext: true, newestNext: true });
    const other = w.diary({ map: otherHandle, mapNext: otherHandle, quest: true,
        hasNext: true, questNext: true, newestNext: true });
    const journalData = w.structs.get(w.context.global.journalDataMap);
    journalData.set('diaryTask', questId); journalData.set('diaryQuest', true);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_reset(), true);
    assert.equal(own.map, -4); assert.equal(own.mapNext, -4);
    assert.equal(otherWithOwnQueued.map, otherHandle);
    assert.equal(otherWithOwnQueued.mapNext, -4); assert.equal(otherWithOwnQueued.hasNext, false);
    assert.equal(ownWithOtherQueued.map, otherHandle);
    assert.equal(ownWithOtherQueued.mapNext, -4); assert.equal(ownWithOtherQueued.hasNext, false);
    assert.equal(other.map, otherHandle); assert.equal(other.mapNext, otherHandle);
    assert.equal(other.hasNext, true); assert.equal(other.questNext, true); assert.equal(other.newestNext, true);
    assert.deepEqual(w.eventCalls.map(call => call.owner), [own, ownWithOtherQueued, otherWithOwnQueued]);
    assert.equal(journalData.get('diaryTask'), 'another_mod_quest'); assert.equal(journalData.get('diaryQuest'), true);
    journalData.set('diaryTask', 'another_mod_quest'); journalData.set('diaryQuest', true);
    w.context.scr_bounty_revamp_commission_journal_reset();
    assert.equal(journalData.get('diaryTask'), 'another_mod_quest'); assert.equal(journalData.get('diaryQuest'), true);
});

check('abandoning a queued bounty update cancels its fade alarm and keeps the currently tracked other quest', () => {
    const w = world({ diaryEvents: true }); w.call('commission_accept', 2);
    const bountyHandle = w.structs.get(w.context.global.questsDataMap).get(questId);
    const otherHandle = w.map([['Name', 'another_mod_quest'], ['isComplete', 0]]);
    const tracked = w.diary({ map: otherHandle, quest: true, newest: true, mapNext: bountyHandle,
        questNext: true, newestNext: false, hasNext: true, stateEvent: 2 });
    const journalData = w.structs.get(w.context.global.journalDataMap);
    journalData.set('diaryTask', 'another_mod_quest'); journalData.set('diaryQuest', true);
    w.diaryEvent(tracked, 'Other_12');
    assert.equal(tracked.stateEvent, 3);
    w.diaryEvent(tracked, 'Other_13');
    assert.equal(tracked.alarm[0], 30);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_abandon(), true);
    assert.equal(tracked.map, otherHandle); assert.equal(tracked.quest, true); assert.equal(tracked.newest, true);
    assert.equal(tracked.mapNext, -4); assert.equal(tracked.hasNext, false);
    assert.equal(tracked.stateEvent, 1); assert.equal(tracked.alarm[0], -1);
    assert.equal(journalData.get('diaryTask'), 'another_mod_quest'); assert.equal(journalData.get('diaryQuest'), true);
    const callbacks = w.eventCalls.length;
    w.advanceAlarms(tracked, 120);
    assert.equal(tracked.map, otherHandle); assert.equal(tracked.stateEvent, 1);
    assert.equal(w.eventCalls.length, callbacks);
    assert.equal(journalData.get('diaryTask'), 'another_mod_quest');
});

check('abandoning the current bounty commits the queued other quest and cannot fire the old fade alarm again', () => {
    const w = world({ diaryEvents: true }); w.call('commission_accept', 2);
    const bountyHandle = w.structs.get(w.context.global.questsDataMap).get(questId);
    const otherHandle = w.map([['Name', 'another_mod_quest'], ['isComplete', 0]]);
    const tracked = w.diary({ map: bountyHandle, quest: true, newest: false, mapNext: otherHandle,
        questNext: true, newestNext: true, hasNext: true, stateEvent: 2 });
    const journalData = w.structs.get(w.context.global.journalDataMap);
    journalData.set('diaryTask', questId); journalData.set('diaryQuest', true);
    w.diaryEvent(tracked, 'Other_12');
    assert.equal(tracked.stateEvent, 3);
    w.diaryEvent(tracked, 'Other_13');
    assert.equal(tracked.alarm[0], 30);
    assert.equal(w.context.scr_bounty_revamp_commission_journal_abandon(), true);
    assert.equal(tracked.map, otherHandle); assert.equal(tracked.quest, true); assert.equal(tracked.newest, true);
    assert.equal(tracked.mapNext, -4); assert.equal(tracked.hasNext, false);
    assert.equal(tracked.stateEvent, 1); assert.equal(tracked.alarm[0], -1);
    assert.equal(journalData.get('diaryTask'), 'another_mod_quest'); assert.equal(journalData.get('diaryQuest'), true);
    const callbacks = w.eventCalls.length;
    w.advanceAlarms(tracked, 120);
    assert.equal(tracked.map, otherHandle); assert.equal(tracked.stateEvent, 1);
    assert.equal(w.eventCalls.length, callbacks);
    assert.equal(journalData.get('diaryTask'), 'another_mod_quest');
});

check('paused and completed journal text survives language-table rebuilds', () => {
    for (const state of ['paused', 'completed']) {
        const w = world(); w.call('commission_accept', 3);
        w.call('commission_on_kill', w.enemy('Brigand'), 1, true);
        if (state === 'paused') {
            w.contract.owner = w.instance('o_stash'); sync(w, -4);
            assert.match(w.context.questText('bounty_revamp_commission_description'), /委托暂缓/);
        } else {
            w.call('commission_claim');
            assert.match(w.context.questText('bounty_revamp_commission_description'), /报酬已经结清/);
        }
        for (const language of [0, 0, 3]) {
            w.context.global.language = language;
            w.context.global.quest_text = w.map();
            assert.equal(sync(w), true);
            assert.equal(w.context.questText(questId), language === 3 ? '商会委托' : 'Guild Commission');
            const description = w.context.questText('bounty_revamp_commission_description');
            assert.match(description, language === 3
                ? (state === 'paused' ? /委托暂缓/ : /报酬已经结清/)
                : (state === 'paused' ? /paused until it is recovered/ : /paid the reward/));
        }
    }
});

check('a permanently destroyed contract and data map remain safe across repeated ticks and journal abandonment', () => {
    for (const completed of [false, true]) {
        const w = world(); w.call('commission_accept', completed ? 3 : 2);
        if (completed) w.call('commission_on_kill', w.enemy('Brigand'), 1, true);
        const round = w.data.get('bounty_revamp_commission_round');
        w.contract.alive = false;
        w.structs.delete(w.contract.data);
        for (const time of [0, 1000, 2000, 60000]) {
            w.setRealTime(time);
            assert.equal(w.context.scr_bounty_revamp_commission_journal_tick(), true);
            assert.equal(w.character.get('bounty_revamp_journal_paused'), true);
            assert.equal(w.context.scr_bounty_revamp_commission_claim(w.contract), false);
            assert.equal(w.context.scr_bounty_revamp_commission_accept(w.contract, 3), false);
        }
        assert.equal(w.context.scr_bounty_revamp_commission_journal_abandon(), true);
        assert.equal(w.character.get('bounty_revamp_journal_cancelled_round'), round);
        assert.deepEqual(journalList(w, 'questsList'), []);
        assert.equal(w.context.scr_bounty_revamp_commission_journal_abandon(), false);
        w.setRealTime(61000);
        assert.equal(w.context.scr_bounty_revamp_commission_journal_tick(), false);
        assert.equal(w.rankEvents.length, 0);
    }
});

check('context wrapper builds bounty dialogue safely and delegates other roots to the original function', () => {
    const w = world();
    const create = w.context.scr_bounty_revamp_dialogue_context_create;
    assert.equal(typeof create, 'function');
    const variables = { bounty_contract: w.contract, preserved: 'value' };
    const bounty = create('bounty_revamp_guild_commissions', variables);
    assert.equal(bounty.RootFragment, 'bounty_revamp_guild_commissions');
    assert.equal(bounty.Variables, variables);
    assert.equal(w.context.global.dialogue_current, bounty);
    assert.equal(w.nativeDialogueCalls.length, 0);
    for (const root of ['elaria_morningstar', 'verren_comm_intro', 'a_future_mod_root']) {
        const input = { root, opaque: { retained: true } };
        const output = create(root, input);
        const call = w.nativeDialogueCalls.at(-1);
        assert.equal(output, call.result);
        assert.deepEqual(call.args, [root, input]);
        assert.equal(call.args[1], input);
        assert.equal(w.context.global.dialogue_current, bounty);
    }
    create('another_root');
    assert.deepEqual(w.nativeDialogueCalls.at(-1).args, ['another_root', undefined]);
    const fallbackCount = w.nativeDialogueCalls.length;
    for (const invalid of [undefined, {}, { bounty_contract: -4 }, { bounty_contract: 'invalid' }])
        assert.equal(create('bounty_revamp_guild_commissions', invalid), undefined);
    w.contract.alive = false;
    assert.equal(create('bounty_revamp_guild_commissions', variables), undefined);
    assert.equal(w.nativeDialogueCalls.length, fallbackCount);
    assert.equal(w.context.global.dialogue_current, bounty);
});

check('avatar wrapper uses the guild portrait and preserves original player and NPC avatar lookups', () => {
    const w = world();
    const create = w.context.scr_bounty_revamp_dialogue_context_create;
    const avatar = w.context.scr_bounty_revamp_dialogue_get_avatar;
    assert.equal(typeof avatar, 'function');
    const bounty = create('bounty_revamp_guild_commissions', { bounty_contract: w.contract });
    const main = bounty.Fragments[bounty.RootFragment];
    for (const [language, name] of [[3, '赏金商会'], [0, 'Bounty Guild']]) {
        w.context.global.language = language;
        assert.deepEqual(Array.from(avatar(main, w.player)), [w.assets.get('s_bounty_shop_avatar'), name]);
        assert.equal(w.nativeAvatarCalls.length, 0);
    }
    const leave = 'bounty_revamp_commission_leave_pc';
    const playerAvatar = avatar(leave, w.player);
    assert.equal(playerAvatar, w.nativeAvatarCalls.at(-1).result);
    assert.deepEqual(w.nativeAvatarCalls.at(-1).args, [leave, w.player]);
    w.context.global.dialogue_current = { Speakers: { original_npc_line: 'Verren' } };
    const npc = w.instance('o_enemy');
    const native = avatar('original_npc_line', npc);
    assert.equal(native, w.nativeAvatarCalls.at(-1).result);
    assert.deepEqual(w.nativeAvatarCalls.at(-1).args, ['original_npc_line', npc]);
    w.context.global.dialogue_current = { RootFragment: 'another_mod_root', Speakers: { shared_speaker_line: 'BountyGuild' } };
    const sharedName = avatar('shared_speaker_line', npc);
    assert.equal(sharedName, w.nativeAvatarCalls.at(-1).result);
    assert.deepEqual(w.nativeAvatarCalls.at(-1).args, ['shared_speaker_line', npc]);
    avatar('unknown_original_line');
    assert.deepEqual(w.nativeAvatarCalls.at(-1).args, ['unknown_original_line', -4]);
});

console.log(`Validated ${passed} scenario groups executing ${executeNames.length + cacheHoverNames.length} production GML functions.`);
console.log('Limits: GML engine compilation, native inventory geometry, save format, death hooks, and rendered menus are validated separately.');
