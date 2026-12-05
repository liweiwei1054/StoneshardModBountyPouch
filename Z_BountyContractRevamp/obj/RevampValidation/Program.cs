using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Decompiler;
using UndertaleModLib.Models;

if (args.FirstOrDefault() == "--asm-api")
{
    foreach (var type in typeof(UndertaleCode).Assembly.GetTypes().Where(type => type.Name.Contains("Assembler")))
    {
        Console.WriteLine(type.FullName);
        foreach (var method in type.GetMethods().Where(method => method.DeclaringType == type))
            Console.WriteLine(method);
    }
    foreach (var method in typeof(UndertaleCode).Assembly.GetTypes().SelectMany(type => type.GetMethods())
        .Where(method => method.Name.Contains("Disassembl")))
        Console.WriteLine(method);
    return 0;
}

if (args.Length < 2)
{
    Console.Error.WriteLine("RevampValidation <source-directory-or-file> <data.win> [function/script names | --all]");
    return 2;
}

var sourceFiles = Directory.Exists(args[0])
    ? Directory.GetFiles(args[0], "*.cs", SearchOption.TopDirectoryOnly).OrderBy(path => path, StringComparer.Ordinal).ToArray()
    : new[] { args[0] };
var functions = new Dictionary<string, string>(StringComparer.Ordinal);
var injections = new Dictionary<string, List<List<InvocationExpressionSyntax>>>(StringComparer.Ordinal);
var assemblyInjections = new Dictionary<string, List<List<InvocationExpressionSyntax>>>(StringComparer.Ordinal);
var trees = sourceFiles.Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file)).ToArray();
var extraction = CSharpCompilation.Create("BountyLiteralExtraction", trees,
    new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });
foreach (var tree in trees)
{
    var root = tree.GetRoot();
    foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
    {
        if (invocation.Expression is MemberAccessExpressionSyntax member
            && member.Expression is IdentifierNameSyntax { Identifier.ValueText: "Msl" }
            && member.Name.Identifier.ValueText == "AddFunction")
        {
            var arguments = invocation.ArgumentList.Arguments;
            if (arguments.Count >= 2)
            {
                var body = ReadLiteral(arguments[0].Expression, extraction);
                var name = ReadLiteral(arguments[1].Expression, extraction);
                if (body is not null && name is not null && !functions.TryAdd(name, body))
                    throw new InvalidOperationException("Duplicate embedded function: " + name);
            }
        }
    }
    foreach (var statement in root.DescendantNodes().OfType<ExpressionStatementSyntax>())
    {
        var chain = new List<InvocationExpressionSyntax>();
        var expression = statement.Expression;
        while (expression is InvocationExpressionSyntax invocation
            && invocation.Expression is MemberAccessExpressionSyntax member)
        {
            chain.Add(invocation);
            expression = member.Expression;
        }
        chain.Reverse();
        if (chain.Count == 0 || chain[0].Expression is not MemberAccessExpressionSyntax first
            || first.Expression is not IdentifierNameSyntax { Identifier.ValueText: "Msl" }
            || first.Name.Identifier.ValueText is not ("LoadGML" or "LoadAssemblyAsString"))
            continue;
        var name = ReadLiteral(chain[0].ArgumentList.Arguments[0].Expression, extraction);
        if (name is null)
            continue;
        var collection = first.Name.Identifier.ValueText == "LoadGML" ? injections : assemblyInjections;
        if (!collection.TryGetValue(name, out var list))
            collection.Add(name, list = new());
        list.Add(chain.Skip(1).ToList());
    }
}
if (args[1] == "--list")
{
    foreach (var name in functions.Keys)
        Console.WriteLine(name);
    Console.WriteLine($"Extracted {functions.Count} functions from {sourceFiles.Length} files.");
    return 0;
}

var names = args.Length > 2
    ? (args[2] == "--all" ? functions.Keys.Concat(args.Skip(3)) : args.Skip(2)).Distinct().ToArray()
    : functions.Keys.Where(name => name.StartsWith("scr_bounty_revamp_", StringComparison.Ordinal)).ToArray();
if (names.Length == 0)
    throw new InvalidOperationException("No functions selected.");
Console.WriteLine($"Read {sourceFiles.Length} top-level C# files; extracted {functions.Count} functions; validating {names.Length} entries.");
using var stream = File.OpenRead(args[1]);
var data = UndertaleIO.Read(stream);
Decompiler.BuildSubFunctionCache(data);
foreach (var function in data.KnownSubFunctions.Values.ToArray())
    data.KnownSubFunctions.TryAdd(function.Name.Content, function);
// Resolve direct calls between new functions even when only a subset is selected.
foreach (var name in functions.Keys)
{
    data.Functions.EnsureDefined(name, data.Strings, fast: true);
}

if (args.ElementAtOrDefault(2) == "--calls")
{
    foreach (var name in args.Skip(3))
    {
        var code = data.Code.ByName(name) ?? throw new InvalidOperationException("Missing code: " + name);
        foreach (var instruction in code.Instructions.Where(instruction => instruction.Kind == UndertaleInstruction.Opcode.Call
            && (instruction.Function.Target.Name.Content.Contains("dialogue_context_create")
                || instruction.Function.Target.Name.Content.Contains("dialogue_get_avatar"))))
            Console.WriteLine(name + ": " + instruction.Function.Target.Name.Content + " argc=" + instruction.ArgumentsCount);
    }
    var button = data.GameObjects.ByName("o_journalQuestDebugFail");
    Console.WriteLine("Journal button sprite: " + button?.Sprite?.Name?.Content + ", width=" + button?.Sprite?.Width);
    return 0;
}

foreach (var name in names)
{
    var code = data.Code.ByName(name);
    if (code != null && assemblyInjections.TryGetValue(name, out var assemblyChains))
    {
        var assembly = code.Disassemble(data.Variables, data.CodeLocals.ByName(code.Name.Content));
        foreach (var chain in assemblyChains)
            assembly = ApplyInjection(name, assembly, chain, extraction);
        foreach (Match call in Regex.Matches(assembly, @"call\.i (gml_Script_scr_bounty_\w+)\(argc="))
            data.Functions.EnsureDefined(call.Groups[1].Value, data.Strings, fast: true);
        var instructions = Assembler.Assemble(assembly, data);
        Console.WriteLine("PASS ASM: " + name + " (" + instructions.Count + " instructions)");
        if (!injections.ContainsKey(name))
            continue;
    }
    if (!functions.TryGetValue(name, out var body))
    {
        if (code is null || !injections.TryGetValue(name, out var chains))
            throw new InvalidOperationException("Missing function or injection: " + name);
        body = Decompiler.Decompile(code, new GlobalDecompileContext(data, false));
        foreach (var chain in chains)
            body = ApplyInjection(name, body, chain, extraction);
    }
    code ??= data.KnownSubFunctions.TryGetValue(name, out var existingFunction)
        ? data.Code.FirstOrDefault(entry => entry.ChildEntries.Any(child => child.Name.Content == existingFunction.Name.Content))
        : null;
    code ??= new UndertaleCode { Name = data.Strings.MakeString("gml_GlobalScript_" + name) };
    var context = new CompileContext(data, code)
    {
        ensureFunctionsDefined = false,
        ensureVariablesDefined = false
    };
    var result = Compiler.CompileGMLText(body, context);
    if (!result.SuccessfulCompile || result.HasError)
    {
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(sourceFiles[0])!, "obj", "failed-" + name + ".gml"), body);
        throw new InvalidOperationException(name + ": " + result.ResultError);
    }
    Console.WriteLine("PASS: " + name + " (" + result.ResultAssembly.Count + " instructions)");
}
Console.WriteLine("Game data was read only; no data.win file was written.");
return 0;

static string? ReadLiteral(ExpressionSyntax expression, CSharpCompilation extraction)
{
    if (expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
        return literal.Token.ValueText;
    var value = extraction.GetSemanticModel(expression.SyntaxTree).GetConstantValue(expression);
    return value.HasValue ? value.Value as string : null;
}

static string ApplyInjection(string name, string body, List<InvocationExpressionSyntax> chain, CSharpCompilation extraction)
{
    string? anchor = null;
    foreach (var step in chain)
    {
        var operation = ((MemberAccessExpressionSyntax)step.Expression).Name.Identifier.ValueText;
        if (operation == "Save")
            continue;
        var argument = step.ArgumentList.Arguments.Count == 0 ? null : ReadLiteral(step.ArgumentList.Arguments[0].Expression, extraction);
        if (argument is null)
            throw new InvalidOperationException($"Unsupported dynamic injection in {name}: {operation}");
        if (operation is "MatchFrom" or "MatchBelow")
        {
            anchor = argument;
            if (operation == "MatchBelow")
            {
                var count = extraction.GetSemanticModel(step.SyntaxTree)
                    .GetConstantValue(step.ArgumentList.Arguments[1].Expression);
                var matchBelow = Regex.Match(body, "(?m)^.*" + Regex.Escape(anchor) + ".*$");
                if (!matchBelow.Success || !count.HasValue || count.Value is not int offset)
                    throw new InvalidOperationException("Invalid assembly MatchBelow: " + name);
                var tailLines = body[matchBelow.Index..].Replace("\r\n", "\n").Split('\n');
                anchor = tailLines[offset];
            }
            continue;
        }
        if (anchor is null || operation is not ("InsertAbove" or "InsertBelow" or "ReplaceBy"))
            throw new InvalidOperationException($"Unsupported injection in {name}: {operation}");
        var match = Regex.Match(body, "(?m)^.*" + Regex.Escape(anchor) + ".*$");
        if (!match.Success)
            throw new InvalidOperationException($"Missing injection anchor in {name}: {anchor}");
        body = operation switch
        {
            "InsertAbove" => body.Insert(match.Index, argument + "\n"),
            "InsertBelow" => body.Insert(match.Index + match.Length, "\n" + argument),
            _ => body.Remove(match.Index, match.Length).Insert(match.Index, argument)
        };
    }
    return body;
}
