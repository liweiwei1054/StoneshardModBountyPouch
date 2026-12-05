const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const validationProject = path.resolve(__dirname, '..', '..');
const project = process.argv[2] ? path.resolve(process.argv[2]) : validationProject;
const nativeDirectory = path.join(validationProject, 'obj', 'ShopTradingValidation', 'Output');
const stateHarness = fs.readFileSync(path.join(validationProject, 'obj', 'StateValidation', 'Run.cjs'), 'utf8');
const parserSource = stateHarness.slice(stateHarness.indexOf('function tokens('), stateHarness.indexOf('function world('));
const { translate, tokens, significant } = new Function('assert',
    `${parserSource}\nreturn { translate, tokens, significant };`)(assert);
const functions = new Map();
const injections = new Map();

function literal(value) {
    return value.startsWith('@') ? value.slice(2, -1).replaceAll('""', '"') : JSON.parse(value);
}

for (const file of fs.readdirSync(project).filter(name => name.endsWith('.cs'))) {
    const source = fs.readFileSync(path.join(project, file), 'utf8');
    for (const match of source.matchAll(/Msl\.AddFunction\(@"((?:""|[^"])*)",\s*"([^"]+)"\);/g))
        functions.set(match[2], match[1].replaceAll('""', '"'));
    for (const match of source.matchAll(/Msl\.LoadGML\("([^"]+)"\)([\s\S]*?)\.Save\(\);/g)) {
        const operations = [...match[2].matchAll(/\.(MatchFrom|InsertAbove|InsertBelow|ReplaceBy)\((@"(?:""|[^"])*"|"(?:\\.|[^"\\])*")\)/g)]
            .map(step => [step[1], literal(step[2])]);
        if (!injections.has(match[1])) injections.set(match[1], []);
        injections.get(match[1]).push(operations);
    }
}

function patchedNative(name) {
    let body = fs.readFileSync(path.join(nativeDirectory, `${name}.gml`), 'utf8').replaceAll('\r\n', '\n');
    for (const chain of injections.get(name) || []) {
        let anchor;
        for (const [operation, argument] of chain) {
            if (operation === 'MatchFrom') { anchor = argument; continue; }
            const lines = body.split('\n');
            const index = lines.findIndex(line => line.includes(anchor));
            assert.ok(index >= 0, `missing production injection anchor in ${name}: ${anchor}`);
            if (operation === 'InsertAbove') lines.splice(index, 0, argument);
            else if (operation === 'InsertBelow') lines.splice(index + 1, 0, argument);
            else lines.splice(index, 1, argument);
            body = lines.join('\n');
        }
    }
    const start = body.indexOf('function ');
    const items = tokens(body.slice(start));
    let depth = 0, end;
    for (const token of items) {
        if (!significant(token)) continue;
        if (token.value === '{') depth++;
        else if (token.value === '}' && --depth === 0) { end = start + token.end; break; }
    }
    assert.ok(end, `missing native function body in ${name}`);
    body = body.slice(start, end);
    return body.replace(/\benum UnknownEnum\s*\{[^}]*\}/g, '')
        .replace(/^(\s*)(else\s+)?if\s+(?!\()([^\r\n]+)$/gm, '$1$2if ($3)')
        .replace(/^(\s*)switch\s+(?!\()([^\r\n]+)$/gm, '$1switch ($2)');
}

const nativeScripts = ['scr_gold_count', 'scr_gold_write_off', 'scr_trade_item'];
const executeNames = ['scr_bounty_shop_is_open', 'scr_bounty_shop_update_special_price',
    'scr_bounty_shop_generate_stock', 'scr_bounty_shop_open', 'scr_bounty_shop_count_stock',
    'scr_bounty_shop_get_rank', 'scr_bounty_cache_get_price', 'scr_bounty_cache_item_ensure',
    'scr_bounty_cache_roll_level', 'scr_bounty_pouch_hotkey_check'];

function world(options = {}) {
    const maps = new Map(), lists = new Map(), assets = new Map(), names = new Map(), references = new Map(), instances = [];
    let nextAsset = 20000, nextData = 100000, timestamp = 100;
    const fixed = { o_inventory: 4748, o_trade_inventory: 4749, o_container_inventory: 4759,
        o_inv_gold: 4776, o_inv_moneybag: 4774, o_inv_moneybag_trade: 2044,
        o_stash_inventory: 1970, o_inv_exchange_bill: 1152 };
    function asset(name) {
        if (!assets.has(name)) {
            const index = fixed[name] || nextAsset++;
            assets.set(name, index); names.set(index, name);
        }
        return assets.get(name);
    }
    function map(entries = []) { const id = nextData++; maps.set(id, new Map(entries)); return id; }
    function list(entries = []) { const id = nextData++; lists.set(id, Array.from(entries)); return id; }
    function instance(name, fields = {}) {
        const item = { object_index: asset(name), owner: -4, alive: true, active: true,
            slotDestroyed: false, guiDestroyed: false, data: map(), price: 0, base_price: 0,
            stack: 1, stack_limit: 10000, category: list(), can_equip: false, can_stack: false,
            select: false, equipped: false, image_alpha: 1, is_open: false, drop_gui_sound: 0,
            ...fields };
        item.id = item;
        instances.push(item);
        return item;
    }
    function resolve(value) {
        if (value && typeof value === 'object' && value.__asset != null)
            return instances.find(item => item.alive && item.object_index === value.__asset);
        if (instances.includes(value)) return value;
        return instances.find(item => item.alive && item.object_index === Number(value));
    }
    function ref(name) {
        if (references.has(name)) return references.get(name);
        const index = asset(name);
        const reference = new Proxy({ __asset: index }, {
            get(target, key) {
                if (key === '__asset') return index;
                if (key === Symbol.toPrimitive) return () => index;
                return resolve(index)?.[key];
            },
            set(target, key, value) { const item = resolve(index); assert.ok(item, `no instance for ${name}`); item[key] = value; return true; }
        });
        references.set(name, reference);
        return reference;
    }
    for (const name of ['o_inventory', 'o_trade_inventory', 'o_container_inventory', 'o_inv_gold',
        'o_inv_moneybag', 'o_inv_exchange_bill', 'o_inv_moneybag_trade', 'c_inv_moneybag', 'o_inv_slot',
        'o_player', 'o_stash_inventory', 'o_inv_weapon_slot', 'o_inv_bounty_shop_contract',
        'o_loot_bounty_shop_contract', 'o_inv_bounty_cache', 'o_loot_bounty_cache', 'o_inv_bounty_moneybag',
        'o_ingame_menu_button', 'o_craftingMenu', 'o_container_parent', 'o_container_backpack',
        'o_stash_inventory_right']) asset(name);
    for (let level = 1; level <= 6; level++) {
        asset(`s_inv_bounty_cache_lv${level}`); asset(`s_loot_bounty_cache_lv${level}`);
    }
    const inventory = instance('o_inventory');
    const player = instance('o_player', { gold: 0, all_money: 0, in_battle: 0 });
    const contract = instance('o_inv_bounty_shop_contract', { owner: inventory,
        bounty_shop_buy_multiplier: options.multiplier || 1.8, bounty_shop_sell_multiplier: 0.3,
        gold: 12000, Restock_Time: 72, singular_stock_list: list(),
        data: map([['idName', options.regular ? 'ordinary_merchant' : 'bounty_shop_contract'],
            ['bounty_shop_points', options.points || 0], ['bounty_shop_stock', list()],
            ['bounty_shop_stock_ready', false], ['bounty_shop_first_stock_generated', false],
            ['bounty_shop_restock_timestamp', timestamp], ['bounty_shop_gold', 12000]]) });
    let trade = options.closed ? undefined : instance('o_trade_inventory', { owner: contract, category: 'all' });
    if (trade) instance('o_inv_moneybag_trade', { owner: trade,
        data: map([['Stack', 12000], ['lootList', list()]]) });
    const stats = new Map(), logs = [], paid = [], events = [];
    const global = { language: 3, locationX: options.brynn ? 10 : 0, locationY: options.brynn ? 10 : 0,
        playerGridX: 0, item_buffer: list(), guiBaseContainerSideLeft: 1,
        bounty_pouch_purchase_enabled: options.purchaseEnabled !== false,
        caravanStashDataList1: list(), caravanStashDataList2: list(),
        caravanStashDataList3: list(), caravanStashDataList4: list(),
        weapons_csv: Array.from({ length: 5 }, (_, i) => ({ Tier: i + 1, Price: (i + 1) * 1000 })),
        armor_csv: Array.from({ length: 5 }, (_, i) => ({ Tier: i + 1, Price: (i + 1) * 2000 })),
        consum_stat_data: map([['artifact_a', map([['Cat', 'treasure'], ['Price', 12000]])],
            ['artifact_b', map([['Cat', 'treasure'], ['Price', 24000]])]]) };
    asset('o_inv_artifact_a'); asset('o_inv_artifact_b');
    const context = {
        global, noone: -4, ds_type_map: 'map', ds_type_list: 'list', UnknownEnum: { Value_0: 0 },
        o_confirm_panel: 0,
        __gml_with_stack: [],
        __gml_instances(value) {
            if (instances.includes(value)) return value.alive ? [value] : [];
            const index = Number(value);
            return instances.filter(item => item.alive && (item.object_index === index
                || index === asset('o_inv_slot') && names.get(item.object_index)?.startsWith('o_inv_')
                || index === asset('c_inv_moneybag') && ['o_inv_moneybag', 'o_inv_moneybag_trade'].includes(names.get(item.object_index))));
        },
        instance_exists: value => !!resolve(value)?.alive,
        instance_find: (value, offset) => context.__gml_instances(value)[offset] || -4,
        instance_is: (item, index) => resolve(item)?.object_index === Number(index),
        object_exists: index => names.has(Number(index)),
        object_get_name: index => names.get(Number(index)),
        object_is_ancestor: () => false,
        asset_get_index: name => assets.get(name) ?? -1,
        __asset_get_index: name => assets.get(name) ?? -1,
        variable_instance_exists: (item, key) => Object.hasOwn(resolve(item) || {}, key),
        variable_instance_get_ext: (item, key, fallback) => Object.hasOwn(resolve(item) || {}, key) ? resolve(item)[key] : fallback,
        variable_instance_set: (item, key, value) => { resolve(item)[key] = value; },
        is_numeric: value => typeof value === 'number',
        is_string: value => typeof value === 'string',
        __is_undefined: value => value === undefined,
        ds_exists: (handle, type) => type === 'map' ? maps.has(handle) : lists.has(handle),
        ds_map_exists: (handle, key) => maps.get(handle).has(key),
        ds_map_find_value: (handle, key) => maps.get(handle).get(key),
        ds_map_find_value_ext: (handle, key, fallback) => maps.get(handle).has(key) ? maps.get(handle).get(key) : fallback,
        ds_map_set: (handle, key, value) => maps.get(handle).set(key, value),
        ds_map_add: (handle, key, value) => maps.get(handle).set(key, value),
        ds_map_replace: (handle, key, value) => maps.get(handle).set(key, value),
        ds_map_change_list: (handle, key, value) => maps.get(handle).set(key, value),
        ds_map_keys_to_array: handle => Array.from(maps.get(handle).keys()),
        ds_list_find_value: (handle, index) => lists.get(handle)[index],
        ds_list_find_index: (handle, value) => lists.get(handle).indexOf(value),
        ds_list_add: (handle, ...values) => lists.get(handle).push(...values),
        ds_list_size: handle => lists.get(handle).length,
        ds_list_empty: handle => lists.get(handle).length === 0,
        __dsDebuggerListCreate: list,
        __dsDebuggerListClear: handle => { lists.get(handle).length = 0; },
        scr_array_get_index: (array, value) => array.indexOf(value),
        array_length: array => array.length,
        array_height_2d: table => table.length,
        array_push: (array, value) => array.push(value),
        array_sort: (array, compare) => array.sort(compare),
        scr_csv_colum_parse: (key, row, table) => table[row][key],
        string_to_real: Number, string: String, round: Math.round, math_round: Math.round,
        max: Math.max, min: Math.min, clamp: (n, a, b) => Math.max(a, Math.min(b, n)),
        chr: String.fromCharCode, ord: value => value.charCodeAt(0), vk_f8: 119,
        keyboard_check_pressed: key => key === 119 && options.f8Pressed !== false,
        keyboard_check: key => key === 56 && options.eightHeld !== false,
        make_colour_rgb: (r, g, b) => r | g << 8 | b << 16,
        irandom: () => 0, irandom_range: low => low, random: () => 0.99,
        scr_bounty_get_chance: value => value,
        scr_bounty_shop_get_pouch_level: () => 1,
        scr_bounty_shop_roll_tier: () => 1,
        scr_bounty_equipment_ensure: () => true,
        scr_bounty_pouch_get_item: item => item,
        scr_bounty_shop_item_ensure: () => true,
        scr_glmap_getLocation: () => ({ x: 10, y: 10 }),
        scr_is_brynn: () => !!options.brynn,
        scr_gold_count_stash: () => 0,
        scr_gold_change_in_container(amount, lootList, data) {
            const available = maps.get(data).get('Stack') || 0;
            const debit = Math.min(available, amount);
            maps.get(data).set('Stack', available - debit);
            return amount - debit;
        },
        scr_timeGetTimestamp: () => timestamp,
        scr_timeGetPassed: before => timestamp - before,
        scr_inventory_get_right_all: () => [inventory],
        scr_inventory_get_cell_free: () => options.full ? -4 : 0,
        scr_can_replace_item: () => !options.full,
        scr_inventory_get_container_by_index: () => 0,
        scr_inventory_container_cells_add: () => {},
        scr_inventory_add(target) { context.__gml_with_stack.at(-1).owner = resolve(target); return true; },
        scr_inventory_add_item(type, target, stack = 1) {
            const owner = target ? resolve(target) : context.__gml_with_stack.at(-1);
            const name = names.get(Number(type));
            const item = instance(name, { owner, stack });
            if (name === 'o_inv_moneybag_trade') maps.get(item.data).set('Stack', 0);
            return item;
        },
        scr_inventory_add_weapon: () => instance('o_inv_test_weapon', { owner: context.__gml_with_stack.at(-1) }),
        scr_inventory_add_consum_category: () => instance('o_inv_test_consum', { owner: context.__gml_with_stack.at(-1) }),
        scr_find_weapon_params: () => undefined,
        scr_guiCreateContainer: (parent, type) => { trade = instance(names.get(Number(type)), { owner: contract, category: 'all' }); return trade; },
        scr_loadContainerContent(stock, type, shift, target) {
            for (const saved of lists.get(stock)) instance(saved.name, { ...saved.fields, owner: target, data: map(saved.data) });
        },
        scr_save_item(stock, owner) {
            lists.get(stock).length = 0;
            for (const item of instances.filter(item => item.alive && item.owner === owner))
                lists.get(stock).push({ name: names.get(item.object_index), fields: { stack: item.stack, price: item.price,
                    base_price: item.base_price }, data: [...maps.get(item.data)] });
        },
        scr_container_add_gold(amount) {
            const item = context.__gml_with_stack.at(-1);
            maps.get(item.data).set('Stack', (maps.get(item.data).get('Stack') || 0) + amount);
            paid.push(amount);
        },
        scr_item_destroy(target) { (target || context.__gml_with_stack.at(-1)).alive = false; },
        scr_item_select: () => {},
        scr_item_placed() {
            if (options.refreshOnPlacement) context.scr_bounty_shop_update_special_price(context.__gml_with_stack.at(-1));
        },
        scr_inv_atr_set: () => {},
        event_user: index => events.push(index),
        scr_inventory_stack: () => true,
        audio_play_sound: () => {}, audio_is_playing: () => false,
        snd_gui_item_sale: 1, snd_skill_craft: 2,
        scr_characterStatsUpdateAdd: (key, value) => stats.set(key, (stats.get(key) || 0) + value),
        scr_settlementSupplyDemandAddPrice: () => {},
        scr_actionsLogAddMessage: message => logs.push(message)
    };
    for (const name of assets.keys()) if (name.startsWith('o_') || name === 'c_inv_moneybag') context[name] = ref(name);
    for (const name of [...executeNames, 'scr_bounty_shop_get_pouch_level', 'scr_bounty_shop_roll_tier',
        'scr_bounty_equipment_ensure', 'scr_bounty_pouch_get_item', 'scr_bounty_shop_item_ensure']) asset(name);
    vm.createContext(context);
    for (const name of executeNames) {
        assert.ok(functions.has(name), `missing production ${name}`);
        vm.runInContext(translate(functions.get(name)), context, { filename: name });
    }
    context.script_execute = (index, ...args) => {
        const name = names.get(index);
        assert.equal(typeof context[name], 'function', `missing ${name}`);
        return context[name](...args);
    };
    for (const name of nativeScripts)
        vm.runInContext(translate(patchedNative(`gml_GlobalScript_${name}`)), context, { filename: `patched_${name}` });
    function close() {
        const stock = maps.get(contract.data).get('bounty_shop_stock');
        context.scr_save_item(stock, trade);
        maps.get(contract.data).set('bounty_shop_stock_ready', true);
        for (const item of instances.filter(item => item.alive && item.owner === trade)) item.alive = false;
        trade.alive = false; trade = undefined;
        context.scr_gold_count();
    }
    function currentStock(name) { return instances.filter(item => item.alive && item.owner === trade && (!name || item.object_index === asset(name))); }
    function gold(amount) { return instance('o_inv_gold', { owner: inventory, stack: amount }); }
    function bill(amount, owner = inventory) { return instance('o_inv_exchange_bill', { owner, stack: amount }); }
    function cache(base, level = 4) { return instance('o_inv_bounty_cache', { owner: trade, base_price: base, price: base,
        data: map([['idName', 'bounty_cache'], ['bounty_cache_level', level], ['bounty_cache_price', base]]) }); }
    function quote(item) { context.scr_bounty_shop_update_special_price(item); return item.price; }
    function buy(item) { context.scr_gold_count(); quote(item); return context.scr_trade_item(ref('o_inventory'), ref('o_trade_inventory'), item); }
    function sell(item) { context.scr_gold_count(); quote(item); return context.scr_trade_item(ref('o_trade_inventory'), ref('o_inventory'), item); }
    return { context, instances, assets, maps, lists, player, inventory, contract, stats, paid,
        instance, map, list, asset, ref, gold, bill, cache, quote, buy, sell, close, currentStock,
        advance(hours) { timestamp += hours; },
        get trade() { return trade; },
        money() { return context.scr_gold_count(); },
        pouches() { return instances.filter(item => item.alive && item.owner === inventory
            && item.object_index === asset('o_inv_bounty_moneybag')); },
        open() { return context.scr_bounty_shop_open(contract); } };
}

let passed = 0;
function check(name, action) { action(); passed++; console.log(`PASS ${name}`); }

check('outside Brynn only the bounty shop accepts bills; arg0=false remains cash only', () => {
    for (const [options, expected] of [[{ regular: true }, 1000], [{}, 11000], [{ regular: true, brynn: true }, 11000]]) {
        const w = world(options); w.gold(1000); w.bill(10000);
        assert.equal(w.money(), expected);
        assert.equal(w.context.scr_gold_count(false), 1000);
    }
    const w = world(); w.bill(10000); assert.equal(w.money(), 10000); w.close(); assert.equal(w.money(), 0);
});

check('bill-only, mixed, multiple-bill payments debit exactly the displayed quote', () => {
    for (const funds of [[10000], [1000, 10000], [10000, 10000, 10000]]) {
        const w = world({ multiplier: 1.8 });
        for (const amount of funds) amount === 1000 ? w.gold(amount) : w.bill(amount);
        const item = w.cache(4000); const before = w.money(); const quoted = w.quote(item);
        assert.equal(quoted, 7200); w.buy(item);
        assert.equal(item.owner, w.inventory);
        assert.equal(before - w.money(), quoted, JSON.stringify({ before, money: w.money(), price: item.price,
            spent: w.stats.get('spent'), paid: w.paid,
            cash: w.instances.filter(value => value.alive && value.object_index === w.asset('o_inv_gold')).map(value => value.stack),
            bills: w.instances.filter(value => value.alive && value.object_index === w.asset('o_inv_exchange_bill')).map(value => value.stack) }));
        assert.equal(w.stats.get('spent'), quoted);
    }
    const w = world({ multiplier: 1.8 }); w.bill(10000); w.bill(10000); w.bill(10000); w.gold(1000);
    const item = w.cache(15000); const before = w.money(); w.buy(item);
    assert.equal(before - w.money(), 27000); assert.equal(w.player.gold, 1000);
});

check('insufficient funds and full inventory keep both payment and merchandise unchanged', () => {
    for (const options of [{}, { full: true }]) {
        const w = world(options); w.bill(options.full ? 10000 : 1000);
        const item = w.cache(4000); const before = w.money(); w.buy(item);
        assert.equal(item.owner, w.trade); assert.equal(w.money(), before); assert.equal(w.paid.length, 0);
    }
});

check('newly bought bill never pays for itself; face value 10000 costs 10300 at every standing', () => {
    for (const multiplier of [1.8, 1.6, 1.28, 1.1]) {
        for (const useBill of [false, true]) {
            const w = world({ multiplier });
            if (useBill) { w.bill(10000); w.gold(300); } else w.gold(10300);
            const sold = w.bill(10000, w.trade); const before = w.money();
            assert.equal(w.quote(sold), 10300); w.buy(sold);
            assert.equal(sold.alive, true); assert.equal(sold.stack, 10000); assert.equal(sold.owner, w.inventory);
            assert.equal(w.money(), 10000); assert.equal(before - w.money(), 300); assert.equal(w.stats.get('spent'), 10300);
            assert.equal(sold.base_price, 0);
        }
    }
});

check('ordinary item prices remain unchanged by the special pricing hook', () => {
    const w = world(); const item = w.instance('o_inv_ordinary', { owner: w.trade, price: 876, base_price: 500 });
    assert.equal(w.quote(item), 876);
});

check('selling ordinary items pays cash and preserves both sides bills in and outside Brynn', () => {
    for (const brynn of [false, true]) {
        for (const stockCount of [0, 1, 5]) {
            const w = world({ brynn });
            w.gold(100); const playerBill = w.bill(10000);
            const shopBills = Array.from({ length: stockCount }, () => w.bill(10000, w.trade));
            const wallet = w.currentStock('o_inv_moneybag_trade')[0];
            const initialCash = w.maps.get(wallet.data).get('Stack');
            const item = w.instance('o_inv_test_junk', { owner: w.inventory, price: 876, base_price: 500 });
            const accepted = w.quote(item); w.sell(item);
            assert.equal(item.owner, w.trade);
            assert.equal(w.maps.get(wallet.data).get('Stack'), initialCash - accepted);
            assert.equal(w.contract.gold, initialCash - accepted);
            assert.equal(w.player.gold, 100 + accepted);
            assert.equal(w.stats.get('incomeTrade'), accepted);
            for (const bill of [playerBill, ...shopBills]) {
                assert.equal(bill.alive, true); assert.equal(bill.stack, 10000);
            }
            assert.equal(playerBill.owner, w.inventory);
            assert.equal(w.currentStock('o_inv_exchange_bill').length, stockCount);

            const purchased = w.cache(4000), before = w.money();
            const purchaseQuote = w.quote(purchased); w.buy(purchased);
            assert.equal(purchased.owner, w.inventory);
            assert.equal(before - w.money(), purchaseQuote);
            assert.equal(playerBill.stack, 10000 - purchaseQuote);
            for (const bill of shopBills) assert.equal(bill.stack, 10000);
        }
    }
});

check('a quote refresh while moving merchandise cannot change the accepted debit', () => {
    for (const billPurchase of [false, true]) {
        const w = world({ refreshOnPlacement: true }); w.gold(20000);
        const item = billPurchase ? w.bill(10000, w.trade) : w.cache(4000);
        const before = w.money(), accepted = w.quote(item); w.buy(item);
        assert.equal(w.stats.get('spent'), accepted);
        assert.equal(w.money(), before - accepted + (billPurchase ? 10000 : 0));
        assert.equal(item.owner, w.inventory); assert.equal(item.alive, true);
    }
});

check('dragging a purchased bill refreshes the correct funds only after attachment', () => {
    const w = world(); w.bill(10000); w.gold(300);
    const item = w.bill(10000, w.trade); w.context.scr_gold_count();
    assert.equal(w.quote(item), 10300);
    w.context.scr_trade_item(w.ref('o_inventory'), w.ref('o_trade_inventory'), item, false);
    assert.equal(item.owner, w.trade); assert.equal(item.alive, true); assert.equal(item.stack, 10000);
    assert.equal(w.money(), 0);
    item.owner = w.inventory;
    const chain = injections.get('gml_Object_o_inv_slot_Step_2')
        .find(steps => steps.some(([operation, text]) => operation === 'MatchFrom' && text === 'scr_item_attach_to_cell(id, _select_cell)'));
    assert.ok(chain, 'missing production drag attachment hook');
    const attached = chain.find(([operation]) => operation === 'InsertBelow')[1];
    vm.runInContext(`function __dragAttached(item) {\n${translate(`with (item) { ${attached} }`)}\n}`, w.context);
    w.context.__dragAttached(item);
    assert.equal(item.price, 0); assert.equal(w.player.all_money, 10000);
});

check('a normal shop outside Brynn rejects a purchase funded only by bills', () => {
    const w = world({ regular: true }); w.bill(10000);
    const item = w.instance('o_inv_ordinary', { owner: w.trade, price: 2000, base_price: 1000 });
    const before = w.money(); w.buy(item);
    assert.equal(before, 0); assert.equal(item.owner, w.trade);
    assert.equal(w.instances.find(value => value.object_index === w.asset('o_inv_exchange_bill')).stack, 10000);
});

check('cache ensure and repeated hover refresh retain the quoted trade price for all six levels', () => {
    const w = world({ multiplier: 1.8 });
    for (let level = 1; level <= 6; level++) {
        const item = w.cache(2000 + level * 100, level); const expected = w.quote(item);
        for (let i = 0; i < 5; i++) {
            w.context.scr_bounty_cache_item_ensure(item);
            assert.equal(item.price, expected);
            assert.equal(w.quote(item), expected);
        }
    }
});

check('five bills per actual restock, no replenishment after close and reopen', () => {
    const w = world({ closed: true });
    assert.equal(w.open(), true); assert.equal(w.currentStock('o_inv_exchange_bill').length, 5);
    for (const bill of w.currentStock('o_inv_exchange_bill')) {
        assert.equal(bill.stack, 10000); assert.equal(w.quote(bill), 10300);
    }
    w.gold(51500);
    for (const bill of [...w.currentStock('o_inv_exchange_bill')]) w.buy(bill);
    assert.equal(w.currentStock('o_inv_exchange_bill').length, 0);
    w.close(); assert.equal(w.open(), true); assert.equal(w.currentStock('o_inv_exchange_bill').length, 0);
    w.close(); w.advance(73); assert.equal(w.open(), true); assert.equal(w.currentStock('o_inv_exchange_bill').length, 5);
});

check('Brynn pouch hotkey spends 8888 from a bill and rejects the next purchase', () => {
    const w = world({ closed: true, brynn: true });
    const bill = w.bill(10000);
    w.context.scr_bounty_pouch_hotkey_check();
    assert.equal(bill.stack, 1112);
    assert.equal(w.money(), 1112);
    assert.equal(w.pouches().length, 1);
    w.context.scr_bounty_pouch_hotkey_check();
    assert.equal(bill.stack, 1112);
    assert.equal(w.pouches().length, 1);
});

check('Brynn pouch hotkey spends exactly 8888 with mixed cash and bills', () => {
    const w = world({ closed: true, brynn: true });
    w.gold(2000); w.bill(7000);
    const before = w.money();
    w.context.scr_bounty_pouch_hotkey_check();
    assert.equal(before - w.money(), 8888);
    assert.equal(w.money(), 112);
    assert.equal(w.pouches().length, 1);
});

check('pouch hotkey rejects insufficient funds without debiting or granting a pouch', () => {
    const w = world({ closed: true, brynn: true });
    w.gold(1000); const bill = w.bill(7887);
    const before = w.money();
    w.context.scr_bounty_pouch_hotkey_check();
    assert.equal(w.money(), before);
    assert.equal(bill.stack, 7887);
    assert.equal(w.pouches().length, 0);
});

check('outside Brynn pouch hotkey rejects bills alone and spends only cash when sufficient', () => {
    for (const cash of [0, 8888]) {
        const w = world({ closed: true });
        if (cash) w.gold(cash);
        const bill = w.bill(10000);
        w.context.scr_bounty_pouch_hotkey_check();
        assert.equal(bill.stack, 10000);
        assert.equal(w.money(), 0);
        assert.equal(w.pouches().length, cash ? 1 : 0);
    }
});

check('pouch hotkey guards reject disabled purchase, missing 8, unpressed F8 and an open shop', () => {
    for (const guard of [{ purchaseEnabled: false }, { eightHeld: false }, { f8Pressed: false }, { closed: false }]) {
        const w = world({ closed: true, brynn: true, ...guard });
        w.gold(10000); const bill = w.bill(10000);
        const before = w.money();
        w.context.scr_bounty_pouch_hotkey_check();
        assert.equal(w.money(), before);
        assert.equal(bill.stack, 10000);
        assert.equal(w.pouches().length, 0);
    }
});

console.log(`Validated ${passed} scenario groups using production GML and patched native payment/trade code.`);
console.log('Native GUI cell placement, rendering, live audio and real game save I/O were mocked; no game data or mod package was written.');
