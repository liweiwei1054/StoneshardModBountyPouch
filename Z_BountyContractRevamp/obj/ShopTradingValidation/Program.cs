using System.IO;
using System.Reflection;
using ModShardLauncher;
using Serilog;
using UndertaleModLib;
using UndertaleModLib.Decompiler;
using UndertaleModLib.Models;

if (args.Length < 3)
    throw new ArgumentException("ShopTradingValidation <data.win> <mod.dll> <private patch methods...>");

Log.Logger = new LoggerConfiguration().MinimumLevel.Warning().CreateLogger();
var baseline = new FileInfo(Path.GetFullPath(args[0]));
var originalLength = baseline.Length;
var originalWrite = baseline.LastWriteTimeUtc;
using var stream = baseline.OpenRead();
var data = DataLoader.data = UndertaleIO.Read(stream);
Decompiler.BuildSubFunctionCache(data);
var originalCounts = data.Code.ToDictionary(code => code.Name.Content, code => code.Instructions.Count);
var assembly = Assembly.LoadFile(Path.GetFullPath(args[1]));
var modType = assembly.GetType("BountyContractRevamp.BountyContractRevamp", throwOnError: true)!;
foreach (var methodName in args.Skip(2))
{
    var method = modType.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new MissingMethodException(modType.FullName, methodName);
    try
    {
        method.Invoke(null, null);
    }
    catch (TargetInvocationException ex)
    {
        var failedOutput = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!, "../../../Output");
        Directory.CreateDirectory(failedOutput);
        foreach (var codeName in new[] { "gml_GlobalScript_scr_gold_count", "gml_GlobalScript_scr_gold_write_off", "gml_GlobalScript_scr_trade_item" })
        {
            var failedCode = data.Code.ByName(codeName)!;
            File.WriteAllText(Path.Combine(failedOutput, codeName + ".gml"),
                Decompiler.Decompile(failedCode, new GlobalDecompileContext(data, false)));
        }
        throw ex.InnerException ?? ex;
    }
    Console.WriteLine("PASS actual MSL invocation: " + methodName);
}

var outputDirectory = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!, "../../../Output");
Directory.CreateDirectory(outputDirectory);
var changed = data.Code.Where(code => !originalCounts.TryGetValue(code.Name.Content, out var count)
    || count != code.Instructions.Count).ToArray();
if (changed.Length == 0)
    throw new InvalidDataException("No compiled code changed.");
foreach (var code in changed)
{
    foreach (var instruction in code.Instructions)
    {
        if (instruction.Function?.Target is { } function && !data.Functions.Contains(function))
            throw new InvalidDataException("Unregistered function in " + code.Name.Content + ": " + function.Name.Content);
        var variable = instruction.Destination?.Target
            ?? (instruction.Value as UndertaleInstruction.Reference<UndertaleVariable>)?.Target;
        if (variable != null && !data.Variables.Contains(variable))
            throw new InvalidDataException("Unregistered variable in " + code.Name.Content + ": " + variable.Name.Content);
    }
    if (code.Instructions.Count > 0)
    {
        var patched = Decompiler.Decompile(code, new GlobalDecompileContext(data, false));
        File.WriteAllText(Path.Combine(outputDirectory, code.Name.Content + ".gml"), patched);
    }
    Console.WriteLine($"PASS compiled references: {code.Name.Content} ({code.Instructions.Count} instructions)");
}
baseline.Refresh();
if (baseline.Length != originalLength || baseline.LastWriteTimeUtc != originalWrite)
    throw new InvalidDataException("The game baseline unexpectedly changed.");
Console.WriteLine("PASS game baseline remained read only. No data.win or package was written.");
