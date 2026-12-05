using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using ModShardLauncher;
using Serilog;
using UndertaleModLib;
using UndertaleModLib.Decompiler;
using UndertaleModLib.Models;

if (args.Length != 2)
    throw new ArgumentException("ShopTestValidation <data.win> <test-mod.dll>");

Log.Logger = new LoggerConfiguration().MinimumLevel.Warning().CreateLogger();
var gamePath = Path.GetFullPath(args[0]);
var gameFile = new FileInfo(gamePath);
var initialLength = gameFile.Length;
var initialWrite = gameFile.LastWriteTimeUtc;
using var stream = File.OpenRead(gamePath);
var data = DataLoader.data = UndertaleIO.Read(stream);
Decompiler.BuildSubFunctionCache(data);
var code = data.Code.ByName("gml_Object_o_inventory_Create_0")
    ?? throw new InvalidDataException("Missing inventory Create event.");
var originalCount = code.Instructions.Count;
var original = Decompiler.Decompile(code, new GlobalDecompileContext(data, false));
if (original.Contains("_test_moneybag", StringComparison.Ordinal))
    throw new InvalidDataException("Expected an unmodified game baseline.");
foreach (var name in new[] { "o_inv_moneybag", "o_inv_exchange_bill" })
    if (data.GameObjects.ByName(name) == null)
        throw new InvalidDataException("Missing money object: " + name);
foreach (var name in new[] { "scr_inventory_add_item", "scr_container_add_gold" })
    if (data.Functions.ByName(name) == null && data.Functions.ByName("gml_Script_" + name) == null)
        throw new InvalidDataException("Missing money function: " + name);

var assembly = Assembly.LoadFile(Path.GetFullPath(args[1]));
var type = assembly.GetType("BountyContractRevamp.BountyContractRevamp", throwOnError: true)!;
var method = type.GetMethod("InjectBountyShopTestFunds", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException(type.FullName, "InjectBountyShopTestFunds");
try
{
    method.Invoke(null, null);
}
catch (TargetInvocationException ex)
{
    throw ex.InnerException ?? ex;
}

var patched = Decompiler.Decompile(code, new GlobalDecompileContext(data, false));
var insertion = patched[original.TrimEnd().Length..].Trim();
if (!patched.StartsWith(original.TrimEnd(), StringComparison.Ordinal))
    throw new InvalidDataException("The original inventory setup unexpectedly changed.");
if (!insertion.StartsWith("if (!global.is_load_game)", StringComparison.Ordinal))
    throw new InvalidDataException("The funds are not guarded by the new-game condition.");
if (Regex.Matches(insertion, @"repeat\s*\(5\)").Count != 2)
    throw new InvalidDataException("Expected two loops issuing five items each.");
foreach (var expected in new[] { "scr_inventory_add_item(o_inv_moneybag)",
    "instance_exists(_test_moneybag)", "with (_test_moneybag)",
    "scr_container_add_gold(2000)", "scr_inventory_add_item(o_inv_exchange_bill, id, 10000)" })
    if (!insertion.Contains(expected, StringComparison.Ordinal))
        throw new InvalidDataException("Missing compiled funds operation: " + expected);
if (code.Instructions.Count <= originalCount)
    throw new InvalidDataException("MSL Save did not install the compiled injection.");
foreach (var instruction in code.Instructions)
{
    if (instruction.Function?.Target is { } function && !data.Functions.Contains(function))
        throw new InvalidDataException("Unregistered function: " + function.Name.Content);
    var variable = instruction.Destination?.Target
        ?? (instruction.Value as UndertaleInstruction.Reference<UndertaleVariable>)?.Target;
    if (variable != null && !data.Variables.Contains(variable))
        throw new InvalidDataException("Unregistered variable: " + variable.Name.Content);
}

gameFile.Refresh();
if (gameFile.Length != initialLength || gameFile.LastWriteTimeUtc != initialWrite)
    throw new InvalidDataException("The game baseline unexpectedly changed.");
Console.WriteLine($"PASS actual MSL InjectBountyShopTestFunds Save: {originalCount} -> {code.Instructions.Count} instructions.");
Console.WriteLine("PASS new-game guard; five 2000-crown bags and five 10000-crown bills; all function and variable references registered.");
Console.WriteLine(insertion);
Console.WriteLine("Game data was read only; no data.win file or package was written.");
