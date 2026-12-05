using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using OpCodes = System.Reflection.Emit.OpCodes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModShardLauncher;
using ModShardLauncher.Mods;
using ModShardPackerReference;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using UndertaleModLib;
using UndertaleModLib.Decompiler;
using UndertaleModLib.Models;

Log.Logger = new LoggerConfiguration().MinimumLevel.Information().WriteTo.Sink(new ConsoleLogSink()).CreateLogger();

try
{
    switch (args.FirstOrDefault())
    {
        case "official" when args.Length == 5:
            return FilePacker.Pack(null, Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), Path.GetFullPath(args[3]), args[4], new[] { typeof(Mod), typeof(UndertaleCode) }) ? 0 : 1;
        case "pack" when args.Length == 6:
            Pack(args[1], args[2], args[3], args[4], args[5]);
            Validate(args[3], args[2], args[1]);
            return 0;
        case "validate" when args.Length is 2 or 4:
            Validate(args[1], args.Length == 4 ? args[2] : null, args.Length == 4 ? args[3] : null);
            return 0;
        case "strings" when args.Length == 3:
            ExtractStrings(args[1], args[2]);
            return 0;
        case "native-hooks" when args.Length == 3:
            ValidateNativeHooks(args[1], args[2]);
            return 0;
        case "function-links" when args.Length == 3:
            ValidateFunctionLinks(args[1], args[2]);
            return 0;
        default:
            Console.Error.WriteLine("official <source> <output-folder> <msl-folder> <msl-version>\npack <source> <dll> <output.sml> <ascii-root> <msl-version>\nvalidate <package.sml> [expected-dll expected-source]");
            return 2;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex);
    return 1;
}

static void ValidateFunctionLinks(string dll, string gameData)
{
    using var stream = File.OpenRead(Path.GetFullPath(gameData));
    var data = DataLoader.data = UndertaleIO.Read(stream);
    bool IsNewFunction(string name)
    {
        name = name.StartsWith("gml_Script_", StringComparison.Ordinal) ? name[11..] : name;
        return name.StartsWith("scr_bounty_revamp_commission_", StringComparison.Ordinal)
            || name.StartsWith("scr_bounty_revamp_dialogue_", StringComparison.Ordinal);
    }
    // Rebuild this release's functions in memory, including when testing an installed release.
    var parents = data.Code.Where(code => code.ParentEntry == null
        && (IsNewFunction(code.Name.Content) || code.ChildEntries.Any(child => IsNewFunction(child.Name.Content)))).ToHashSet();
    foreach (var code in data.Code.Where(code => parents.Contains(code)
        || (code.ParentEntry != null && parents.Contains(code.ParentEntry))).ToArray())
        data.Code.Remove(code);
    foreach (var script in data.Scripts.Where(script => IsNewFunction(script.Name.Content)).ToArray())
        data.Scripts.Remove(script);
    foreach (var function in data.Functions.Where(function => IsNewFunction(function.Name.Content)).ToArray())
        data.Functions.Remove(function);
    foreach (var locals in data.CodeLocals.Where(locals => IsNewFunction(locals.Name.Content)).ToArray())
        data.CodeLocals.Remove(locals);
    data.KnownSubFunctions = null;
    Decompiler.BuildSubFunctionCache(data);
    var assembly = Assembly.LoadFile(Path.GetFullPath(dll));
    var type = assembly.GetTypes().Single(type => !type.IsAbstract && type.IsSubclassOf(typeof(Mod)));
    void Invoke(string name) => (type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new MissingMethodException(type.FullName, name)).Invoke(null, null);
    if (data.Functions.ByName("gml_Script_scr_bounty_get_difficulty_multiplier") == null)
        Invoke("AddBountyDifficultyFunctions");
    if (data.Functions.ByName("gml_Script_scr_bounty_revamp_carried_contract") == null)
        Invoke("AddBountyProgressFunctions");
    if (data.Functions.ByName("gml_Script_scr_bounty_revamp_commission_accept") == null)
        Invoke("AddBountyCommissionFunctions");
    foreach (var method in new[] { "AddBountyCommissionJournalFunctions", "AddBountyCommissionDialogueFunctions" })
        Invoke(method);
    var unresolved = data.Functions.Where(function => IsNewFunction(function.Name.Content)
        && !data.Code.Any(code => code.Name.Content == function.Name.Content && code.ParentEntry != null))
        .Select(function => function.Name.Content).ToArray();
    if (unresolved.Length != 0)
        throw new InvalidDataException("Unresolved bounty functions at game load: " + string.Join(", ", unresolved));
    foreach (var parent in data.Code.Where(code => code.ParentEntry == null && IsNewFunction(code.Name.Content)))
    foreach (var instruction in parent.Instructions)
    {
        var function = instruction.Function?.Target
            ?? (instruction.Value as UndertaleInstruction.Reference<UndertaleFunction>)?.Target;
        if (function == null || !IsNewFunction(function.Name.Content))
            continue;
        if (!data.Functions.Contains(function) || !data.Scripts.Any(script => script.Name.Content == function.Name.Content))
            throw new InvalidDataException("Dangling function reference: " + function.Name.Content);
    }
    foreach (var parent in data.Code.Where(code => code.ParentEntry == null
        && code.Name.Content.StartsWith("scr_bounty_revamp_commission_dialogue_", StringComparison.Ordinal)))
    {
        if (parent.ChildEntries.Any(child => child.Name.Content.StartsWith("gml_Script____struct___", StringComparison.Ordinal)))
            throw new InvalidDataException("Unexpected synthesized dialogue struct constructor: " + parent.Name.Content);
        foreach (var instruction in parent.Instructions)
        {
            var variable = instruction.Destination?.Target
                ?? (instruction.Value as UndertaleInstruction.Reference<UndertaleVariable>)?.Target;
            if (variable != null && !data.Variables.Contains(variable))
                throw new InvalidDataException("Unregistered dialogue variable reference: " + variable.Name.Content);
        }
    }
    foreach (var name in new[] { "scr_bounty_revamp_commission_dialogue_open", "scr_bounty_revamp_commission_dialogue_context" })
    {
        var code = data.Code.ByName(name) ?? throw new InvalidDataException(name);
        if (!code.Instructions.Any(instruction => instruction.Kind == UndertaleInstruction.Opcode.Call
            && instruction.Function?.Target?.Name.Content == "json_parse")
            || !code.Instructions.Any(instruction => instruction.Kind == UndertaleInstruction.Opcode.Call
                && instruction.Function?.Target?.Name.Content == "variable_struct_set"))
            throw new InvalidDataException("Missing runtime dialogue struct construction: " + name);
    }
    var functionCount = data.Functions.Count(function => IsNewFunction(function.Name.Content));
    Console.WriteLine($"PASS all {functionCount} bounty commission functions resolve to compiled script bodies; no unresolved forward calls.");
    Console.WriteLine("PASS dialogue parameters and contexts use runtime structs, without synthesized constructors or dangling variable references.");
    using var roundtrip = new MemoryStream();
    UndertaleIO.Write(roundtrip, data);
    roundtrip.Position = 0;
    var reader = new UndertaleReader(roundtrip)
    {
        FilePath = Path.GetFullPath(gameData),
        Directory = Path.GetDirectoryName(Path.GetFullPath(gameData))
    };
    var restored = reader.ReadUndertaleData();
    reader.ThrowIfUnreadObjects();
    foreach (var name in new[] { "scr_bounty_revamp_commission_base_reward", "scr_bounty_revamp_commission_accept",
        "scr_bounty_revamp_commission_dialogue_open", "scr_bounty_revamp_commission_dialogue_context" })
    {
        var code = restored.Code.ByName(name) ?? throw new InvalidDataException("Lost commission code after serialization: " + name);
        if (code.ChildEntries.Count != 1 || code.ChildEntries[0].Name.Content != "gml_Script_" + name)
            throw new InvalidDataException("Unexpected commission child entries after serialization: " + name);
        foreach (var instruction in code.Instructions)
        {
            var variable = instruction.Destination?.Target
                ?? (instruction.Value as UndertaleInstruction.Reference<UndertaleVariable>)?.Target;
            if (variable != null && !restored.Variables.Contains(variable))
                throw new InvalidDataException("Broken serialized dialogue variable: " + variable.Name.Content);
            if (instruction.Function?.Target is { } function && !restored.Functions.Contains(function))
                throw new InvalidDataException("Broken serialized dialogue function: " + function.Name.Content);
        }
    }
    Console.WriteLine("PASS in-memory game data write/read roundtrip preserves dialogue functions and variable references.");
    Console.WriteLine("Game data was read only; no data.win file was written.");
}

static void ValidateNativeHooks(string dll, string gameData)
{
    using var stream = File.OpenRead(Path.GetFullPath(gameData));
    DataLoader.data = UndertaleIO.Read(stream);
    Decompiler.BuildSubFunctionCache(DataLoader.data);
    var assembly = Assembly.LoadFile(Path.GetFullPath(dll));
    var type = assembly.GetTypes().Single(type => !type.IsAbstract && type.IsSubclassOf(typeof(Mod)));
    void Invoke(string name) => (type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new MissingMethodException(type.FullName, name)).Invoke(null, null);
    // An installed game may already contain the previous release's bounty functions.
    if (DataLoader.data.Functions.ByName("gml_Script_scr_bounty_get_difficulty_multiplier") == null)
        Invoke("AddBountyDifficultyFunctions");
    if (DataLoader.data.Functions.ByName("gml_Script_scr_bounty_revamp_commission_accept") == null)
        Invoke("AddBountyCommissionFunctions");
    Invoke("AddBountyCommissionJournalFunctions");
    Invoke("AddBountyCommissionDialogueFunctions");
    var targets = new[] {
        (Code: "gml_GlobalScript_scr_dialogue_start", Original: "gml_Script_scr_dialogue_context_create", Wrapper: "gml_Script_scr_bounty_revamp_dialogue_context_create"),
        (Code: "gml_GlobalScript_DialogueFlow", Original: "gml_Script_dialogue_get_avatar", Wrapper: "gml_Script_scr_bounty_revamp_dialogue_get_avatar")
    };
    var snapshots = targets.Select(target => {
        var code = DataLoader.data.Code.ByName(target.Code) ?? throw new InvalidDataException(target.Code);
        return (Code: code, Length: code.Length,
            Instructions: code.Instructions.ToArray(),
            Addresses: code.Instructions.Select(instruction => instruction.Address).ToArray(),
            Calls: code.Instructions.Select(instruction => instruction.Function?.Target?.Name.Content).ToArray(),
            Offsets: code.ChildEntries.Select(child => child.Offset).ToArray());
    }).ToArray();
    Invoke("PatchBountyCommissionDialogue");
    for (var i = 0; i < targets.Length; i++)
    {
        var target = targets[i];
        var before = snapshots[i];
        var code = before.Code;
        if (code.Length != before.Length || !code.Instructions.SequenceEqual(before.Instructions)
            || !code.Instructions.Select(instruction => instruction.Address).SequenceEqual(before.Addresses)
            || !code.ChildEntries.Select(child => child.Offset).SequenceEqual(before.Offsets))
            throw new InvalidDataException("Native code layout changed: " + target.Code);
        var replacements = 0;
        for (var j = 0; j < code.Instructions.Count; j++)
        {
            var instruction = code.Instructions[j];
            var afterName = instruction.Function?.Target?.Name.Content;
            if (afterName == before.Calls[j])
                continue;
            if (before.Calls[j] != target.Original || afterName != target.Wrapper
                || instruction.ArgumentsCount != 2)
                throw new InvalidDataException("Unexpected native call mutation: " + target.Code);
            if (!DataLoader.data.Code.Any(parent => parent.ChildEntries.Any(child => child.Name.Content == afterName)))
                throw new InvalidDataException("Wrapper has no compiled function body: " + afterName);
            replacements++;
        }
        if (replacements != 1)
            throw new InvalidDataException("Unexpected replacement count: " + target.Code);
        Console.WriteLine("PASS native call replacement and preserved layout: " + target.Code);
    }
    Invoke("InjectBountyCommissionJournal");
    Invoke("InjectBountyCommissionContextMenu");
    var player = DataLoader.data.Code.ByName("gml_Object_o_player_Step_0");
    if (player.Instructions.Count(instruction => instruction.Kind == UndertaleInstruction.Opcode.Call
        && instruction.Function?.Target?.Name.Content == "gml_Script_scr_bounty_revamp_commission_journal_tick") != 1)
        throw new InvalidDataException("Missing or duplicated journal tick hook.");
    Console.WriteLine("PASS actual MSL function registration, dialogue guard, journal object/events, player tick and context menu.");
    Console.WriteLine("Game data was read only; no data.win file was written.");
}

static void ExtractStrings(string package, string output)
{
    var parsed = FileReader.Read(Path.GetFullPath(package)) ?? throw new InvalidDataException("MSL FileReader rejected the package.");
    var codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.FieldType == typeof(OpCode))
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => unchecked((ushort)code.Value));
    var literals = new Dictionary<string, string[]>();
    foreach (var type in parsed.Assembly.GetTypes())
    foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il == null)
            continue;
        var strings = new List<string>();
        for (var offset = 0; offset < il.Length;)
        {
            ushort value = il[offset++];
            if (value == 0xfe)
                value = (ushort)(0xfe00 | il[offset++]);
            var code = codes[value];
            if (code == OpCodes.Ldstr)
                strings.Add(method.Module.ResolveString(BitConverter.ToInt32(il, offset)));
            offset += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, offset),
                _ => 4
            };
        }
        if (strings.Count > 0)
            literals[type.FullName + "." + method.Name] = strings.ToArray();
    }
    File.WriteAllText(Path.GetFullPath(output), JsonSerializer.Serialize(literals, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
    Console.WriteLine($"Extracted string literals from {literals.Count} methods to {Path.GetFullPath(output)}.");
}

static List<(string Name, byte[] Data)> CollectAssets(string source, string root)
{
    source = Path.GetFullPath(source);
    if (root.Any(c => c > 127) || string.IsNullOrWhiteSpace(root) || root.IndexOfAny(Path.GetInvalidFileNameChars()) != -1)
        throw new ArgumentException("The internal root must be an ASCII filename.", nameof(root));

    return new[] { ".png", ".lua", ".gml", ".asm" }
        .SelectMany(extension => Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
            .Where(path => string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase))
            .Where(path => !Path.GetRelativePath(source, path).Split(Path.DirectorySeparatorChar).SkipLast(1)
                .Any(segment => segment == "bin" || segment == "obj" || segment.StartsWith('.')))
            .OrderBy(path => Path.GetRelativePath(source, path), StringComparer.Ordinal)
            .Select(path => (root + "\\" + Path.GetRelativePath(source, path).Replace('/', '\\'), File.ReadAllBytes(path))))
        .ToList();
}

static void Pack(string source, string dll, string output, string root, string version)
{
    output = Path.GetFullPath(output);
    if (Path.GetFileNameWithoutExtension(output) != root)
        throw new ArgumentException("Package filename and internal root must match for icon handling.");
    if (File.Exists(output))
        throw new IOException("Refusing to overwrite an existing package: " + output);
    if (!version.StartsWith('v') || version.Skip(1).Any(c => !char.IsAsciiDigit(c) && c != '.'))
        throw new ArgumentException("Use the launcher version in the form v0.13.2.0.");

    var files = CollectAssets(source, root);
    var assemblyBytes = File.ReadAllBytes(dll);
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
    using (var writer = new BinaryWriter(stream, Encoding.UTF8))
    {
        writer.Write(Encoding.ASCII.GetBytes("MSLM"));
        writer.Write(Encoding.ASCII.GetBytes(version));
        var offset = 0;
        foreach (var extension in new[] { ".png", ".lua", ".gml", ".asm" })
        {
            var group = files.Where(file => string.Equals(Path.GetExtension(file.Name), extension, StringComparison.OrdinalIgnoreCase)).ToArray();
            writer.Write(group.Length);
            foreach (var file in group)
            {
                var name = Encoding.UTF8.GetBytes(file.Name);
                writer.Write(name.Length);
                writer.Write(name);
                writer.Write(offset);
                writer.Write(file.Data.Length);
                offset = checked(offset + file.Data.Length);
            }
        }
        foreach (var file in files)
            writer.Write(file.Data);
        writer.Write(assemblyBytes.Length);
        writer.Write(assemblyBytes);
    }
    Console.WriteLine($"Packed {files.Count} assets and {assemblyBytes.Length} assembly bytes: {output}");
}

static void Validate(string path, string? expectedDll, string? source)
{
    path = Path.GetFullPath(path);
    var parsed = FileReader.Read(path) ?? throw new InvalidDataException("MSL FileReader rejected the package.");
    var modType = parsed.Assembly.GetTypes().Single(type => !type.IsAbstract && type.IsSubclassOf(typeof(Mod)));
    var mod = (Mod)Activator.CreateInstance(modType)!;
    if (parsed.Icon.Length == 0)
        throw new InvalidDataException("The package has no loadable icon.");
    if (parsed.Files.Any(file => file.name != parsed.Name + "\\icon.png" && Path.GetFileName(file.name) == "icon.png"))
        throw new InvalidDataException("The icon path would be loaded as a game sprite.");
    if (source != null)
    {
        var expected = CollectAssets(source, parsed.Name);
        if (parsed.Files.Count != expected.Count)
            throw new InvalidDataException("Unexpected asset count.");
        foreach (var file in expected)
        {
            if (!parsed.Files.Any(entry => entry.name == file.Name))
                throw new InvalidDataException("Missing asset: " + file.Name);
            if (!SHA256.HashData(parsed.GetFile(file.Name)).SequenceEqual(SHA256.HashData(file.Data)))
                throw new InvalidDataException("Asset checksum mismatch: " + file.Name);
        }
    }
    if (expectedDll != null)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);
        stream.Position = parsed.FileOffset + parsed.Files.Max(file => file.offset + file.length);
        var bytes = reader.ReadBytes(reader.ReadInt32());
        if (stream.Position != stream.Length || !SHA256.HashData(bytes).SequenceEqual(SHA256.HashData(File.ReadAllBytes(expectedDll))))
            throw new InvalidDataException("Assembly checksum or package length mismatch.");
    }
    Console.WriteLine($"MSL FileReader accepted {parsed.Name}: {mod.Name}, {mod.Version}, {parsed.Files.Count} assets, icon {parsed.Icon.Length} bytes, assembly {parsed.Assembly.GetName().Name}, type {modType.FullName}.");
}

sealed class ConsoleLogSink : ILogEventSink
{
    public void Emit(LogEvent logEvent) => Console.WriteLine(logEvent.RenderMessage());
}
