using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

internal static class Program
{
    private static string UpperLocale = "ko";
    private static bool UpperLocalePrefix(ref string __result) { __result = UpperLocale; return false; }
    private static void Main(string[] args)
    {
        if (args.Length < 3 || args.Length > 5)
            throw new ArgumentException("Expected: mod DLL, game Managed directory, runtime 0Harmony.dll, optional BetterLiquidScanner.dll and UpperLevels.dll");

        if (!StringComparer.OrdinalIgnoreCase.Equals(typeof(Harmony).Assembly.Location, args[2]))
            throw new InvalidOperationException($"Unexpected Harmony: {typeof(Harmony).Assembly.Location}");
        var mod = Assembly.LoadFrom(args[0]);
        Verify(mod, args[1]);
        CheckManagedDisplayDebugProjection(mod, args[1]);
        CheckRuntimeCatalogs(mod);
        if (args.Length >= 4) CheckScannerFormatting(mod, Assembly.LoadFrom(args[3]));
        if (args.Length == 5) CheckJoeCardNames(mod, Assembly.LoadFrom(args[4]));
    }

    private static void Verify(Assembly mod, string game)
    {
        var scan = ModScanner.Scan(new[] { mod.Location },
            System.IO.Directory.GetFiles(game, "*.dll").Select(Path.GetFileNameWithoutExtension),
            Path.GetDirectoryName(mod.Location), false);
        if (scan.Refused || scan.Error != null || scan.Capabilities.Count != 0 || scan.HardFlags.Count != 0 || scan.Pending.Count != 0 || scan.UsesDeprecatedCapability)
            throw new InvalidOperationException($"Mod scan failed: {scan.Error}\n{scan.FormatFindings(20)}");
        Console.WriteLine("default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false error=null");

        var harmony = new Harmony("probably-translated.compatibility-test");
        harmony.PatchAll(mod);
        if (harmony.GetPatchedMethods().Any())
            throw new InvalidOperationException("Assembly scan patched targets before the bridge enabled them.");

        CheckTarget(mod, typeof(SmartInventoryArrange.UnifiedSettingsGui).GetConstructor(new[] { typeof(ModConfig) }));
        CheckTarget(mod, typeof(SmartInventoryArrange.RussianText).TypeInitializer);
        Console.WriteLine($"constructor-compatibility=ok harmony={typeof(Harmony).Assembly.GetName().Version}");
    }

    private static void CheckManagedDisplayDebugProjection(Assembly mod, string game)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var overlayType = mod.GetType("ProbablyStolenKo.ManagedDisplayOverlay", throwOnError: true);
        var install = overlayType.GetMethod("InstallDebugProjection", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(overlayType.FullName, "InstallDebugProjection");
        var overlay = Activator.CreateInstance(overlayType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Array.Empty<object>(), null);

        var mods = (List<LoadedMod>)typeof(ModLoader).GetField("mods", all).GetValue(null);
        var savedMods = mods.ToArray();
        var assemblies = (HashSet<string>)typeof(ModLoader).GetField("gameAssemblyNames", all).GetValue(null);
        var savedAssemblies = assemblies.ToArray();
        var harmony = new Harmony("probably-translated.debug-display-test");
        try
        {
            mods.Clear();
            mods.Add(new LoadedMod
            {
                Manifest = new ModManifest { ID = "probably-stolen-ko-localization", Name = "Probably Translated" },
                Assembly = mod,
                FolderPath = Path.GetDirectoryName(mod.Location),
                DllPath = mod.Location,
                IsEnabled = true
            });
            foreach (var path in System.IO.Directory.GetFiles(game, "*.dll"))
                assemblies.Add(Path.GetFileNameWithoutExtension(path));

            try { install.Invoke(overlay, new object[] { harmony }); }
            catch (TargetInvocationException error) when (error.InnerException != null) { throw error.InnerException; }

            var patched = harmony.GetPatchedMethods().Select(method => method.Name).ToList();
            if (patched.Count != 2 || !patched.Contains("ApplySearch") ||
                (!patched.Contains("AddEntryButton") && !patched.Contains("BuildCategoryColumn")))
                throw new InvalidOperationException("Unexpected debug projection patched methods: " + string.Join(", ", patched));

            Console.WriteLine("managed-display-debug-projection=ok patched=" + string.Join(",", patched));
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            mods.Clear();
            mods.AddRange(savedMods);
            assemblies.Clear();
            foreach (var name in savedAssemblies) assemblies.Add(name);
        }
    }

    private static void CheckRuntimeCatalogs(Assembly mod)
    {
        const BindingFlags staticPrivate = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const BindingFlags instanceAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var modDir = Path.GetDirectoryName(mod.Location);
        var workshopJson = File.ReadAllText(Path.Combine(modDir, "workshop-ko-runtime.json"));
        var managedJson = File.ReadAllText(Path.Combine(modDir, "managed-ko-runtime.json"));

        var workshopType = mod.GetType("ProbablyStolenKo.WorkshopPayloadCatalog", throwOnError: true);
        var managedType = mod.GetType("ProbablyStolenKo.ManagedLiteralCatalog", throwOnError: true);
        var parseWorkshop = workshopType.GetMethod("Parse", staticPrivate)
            ?? throw new MissingMethodException(workshopType.FullName, "Parse");
        var parseManaged = managedType.GetMethod("Parse", staticPrivate)
            ?? throw new MissingMethodException(managedType.FullName, "Parse");

        object workshopCatalog;
        object managedCatalog;
        try
        {
            workshopCatalog = parseWorkshop.Invoke(null, new object[]
            {
                workshopJson,
                (Func<string, string>)(rel => File.ReadAllText(Path.Combine(modDir, rel)))
            });
            managedCatalog = parseManaged.Invoke(null, new object[] { managedJson });
        }
        catch (TargetInvocationException error) when (error.InnerException != null)
        {
            throw error.InnerException;
        }

        var wCount = (int)workshopType.GetProperty("Count", instanceAny).GetValue(workshopCatalog, null);
        var mTargets = ((IDictionary)managedType.GetProperty("Targets", instanceAny).GetValue(managedCatalog, null)).Count;
        if (wCount <= 0 || mTargets <= 0)
            throw new InvalidOperationException($"Unexpected catalog sizes: workshop={wCount}, managed_targets={mTargets}");

        Console.WriteLine($"runtime-catalogs=ok workshop={wCount} managed_targets={mTargets}");
    }

    private static void CheckScannerFormatting(Assembly mod, Assembly scanner)
    {
        const BindingFlags staticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
        const BindingFlags instancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
        Type BridgeType(string name) => mod.GetType("ProbablyStolenKo." + name, throwOnError: true);
        var original = AccessTools.Method(scanner.GetType("BetterLiquidScanner.L10n", throwOnError: true), "T",
            new[] { typeof(string), typeof(object[]) });
        var text = (Func<string, object[], string>)original.CreateDelegate(typeof(Func<string, object[], string>));
        var originalUnknown = text("no_such_scanner_key", Array.Empty<object>());

        var create = BridgeType("GeneratedManagedBindings").GetMethod("Create", staticPrivate);
        var binding = ((IEnumerable)create.Invoke(null, new object[] { "better_liquid_scanner" })).Cast<object>().Single();
        object Property(object obj, string name) => obj.GetType().GetProperty(name, instancePrivate).GetValue(obj);
        string payload = File.ReadAllText(Path.Combine(Path.GetDirectoryName(mod.Location), "managed-ko-runtime.json"));
        var catalog = BridgeType("ManagedLiteralCatalog").GetMethod("Parse", staticPrivate).Invoke(null, new object[] { payload });
        var target = ((IDictionary)Property(catalog, "Targets"))["better_liquid_scanner"];
        var route = ((IList)Property(target, "Routes"))[(int)Property(binding, "RouteIndex")];
        var routes = (IDictionary)BridgeType("ManagedLiteralOverlay").GetField("ResultBindingRoutes", staticPrivate).GetValue(null);
        var id = (int)Property(binding, "Id");
        var patch = ((Type)Property(binding, "PatchType")).GetMethod((string)Property(binding, "PatchMethodName"), staticPrivate);
        var harmony = new Harmony("probably-translated.scanner-format-test");
        routes.Add(id, Property(route, "Entries"));
        try
        {
            harmony.Patch(original, prefix: new HarmonyMethod(patch));
            void Expect(string expected, string key, params object[] args)
            {
                var actual = text(key, args);
                if (!StringComparer.Ordinal.Equals(expected, actual))
                    throw new InvalidOperationException($"Scanner {key}: expected [{expected}], got [{actual}].");
            }
            Expect("총 부피: 100 mL", "total_volume", "100 mL");
            Expect(": 30 mL", "inline_volume", "30 mL");
            Expect("물\n30 mL (30.00%)", "component_tooltip", "물", "30 mL", "30.00%");
            Expect("30000 uL", "amount_exact", 30000L);
            Expect("성분 비율", "composition_title");
            Expect(originalUnknown, "no_such_scanner_key");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            routes.Remove(id);
        }
        Console.WriteLine("scanner-formatting=ok volume, inline amount, tooltip, exact amount, static label, unknown key");
    }

    private static void CheckJoeCardNames(Assembly mod, Assembly upper)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var adapter = mod.GetType("ProbablyStolenKo.UpperLanguageOverlay", true);
        var original = upper.GetType("UpperLevels.JoeCardNamePatch", true).GetMethod("Postfix", all);
        var read = typeof(PatchProcessor).GetMethods(BindingFlags.Static | BindingFlags.Public)
            .Single(method => method.Name == "GetOriginalInstructions" && method.GetParameters().Length == 2 && !method.GetParameters()[1].ParameterType.IsByRef);
        var native = ((IEnumerable<CodeInstruction>)read.Invoke(null, new object[] { original, null })).ToList();
        var nativeName = CompileChain(native, "NativeJoeCardName", "Replace");
        var patched = ((IEnumerable<CodeInstruction>)adapter.GetMethod("ReplacementTranspiler", all)
            .Invoke(null, new object[] { native, original })).ToList();

        Func<string, string> CompileChain(List<CodeInstruction> code, string name, string replacementMethod)
        {
            var first = code.FindIndex(instruction => instruction.opcode == OpCodes.Ldstr && Equals(instruction.operand, "乔·王尔德"));
            var calls = 0;
            var end = first;
            for (; end >= 0 && end < code.Count; end++)
                if (code[end].operand is MethodInfo method && method.Name == replacementMethod && ++calls == 4) break;
            if (first < 0 || calls != 4 || end == code.Count)
                throw new InvalidOperationException("The actual Joe card's four replacement consumers were not found.");
            // Execute the actual native/transpiled string chain, excluding only its Unity text getter/setter.
            // This disposable test emits code; the shipped localization assembly does not.
            var function = new DynamicMethod(name, typeof(string), new[] { typeof(string) }, typeof(Program).Module, true);
            var il = function.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            for (int i = first; i <= end; i++)
            {
                var instruction = code[i];
                if (instruction.opcode == OpCodes.Ldstr) il.Emit(instruction.opcode, (string)instruction.operand);
                else if (instruction.opcode == OpCodes.Ldc_I4) il.Emit(instruction.opcode, (int)instruction.operand);
                else if (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) il.Emit(instruction.opcode, (MethodInfo)instruction.operand);
                else if (instruction.opcode.OperandType == OperandType.InlineNone) il.Emit(instruction.opcode);
                else throw new InvalidOperationException("Unexpected operation in the native Joe card replacement chain.");
            }
            il.Emit(OpCodes.Ret);
            return (Func<string, string>)function.CreateDelegate(typeof(Func<string, string>));
        }

        var localizedName = CompileChain(patched, "LocalizedJoeCardName", "ReplaceAuthored");
        var current = adapter.GetField("_current", all);
        var previous = current.GetValue(null);
        var owner = Activator.CreateInstance(adapter, all & ~BindingFlags.Static, null, Array.Empty<object>(), null);
        adapter.GetField("_owner", all).SetValue(owner, new LoadedMod { Manifest = new ModManifest { ID = "upper_levels" }, Assembly = upper, IsEnabled = true });
        adapter.GetField("_active", all).SetValue(owner, (Func<bool>)(() => true));
        var korean = adapter.GetField("_korean", all);
        current.SetValue(null, owner);
        var locale = new Harmony("probably-translated.upper-card-locale-test");
        locale.Patch(AccessTools.DeclaredMethod(typeof(LocHelper), nameof(LocHelper.GetCurrentLocaleCode)), prefix: new HarmonyMethod(typeof(Program), nameof(UpperLocalePrefix)));
        try
        {
            var names = new[] { "乔·王尔德", "乔・王尔德", "Joe Wild", "JOE WILD" };
            foreach (var enabled in new[] { true, false, true })
            {
                UpperLocale = enabled ? "ko" : "en";
                korean.SetValue(owner, enabled);
                foreach (var name in names)
                    if (localizedName(name) != (enabled ? "카이 와일드" : nativeName(name)))
                        throw new InvalidOperationException("Joe card name replacement changed its needle or missed the native input: " + name);
                if (localizedName("조 와일드") != (enabled ? "카이 와일드" : "조 와일드"))
                    throw new InvalidOperationException("Original Korean Joe card name did not follow locale changes.");
                foreach (var custom in new[] { "Player-authored card", "카이 와일드", "서명: 조 와일드" })
                    if (localizedName(custom) != custom) throw new InvalidOperationException("Unrelated or custom card text changed.");
            }
        }
        finally { current.SetValue(null, previous); locale.UnpatchAll(locale.Id); }
        if (localizedName("Joe Wild") != nativeName("Joe Wild"))
            throw new InvalidOperationException("Inactive Joe card overlay did not preserve the native result.");
        Console.WriteLine("upper-joe-card=ok actual native/transpiled string consumers; EN/ZH/original-Korean; ko/en/ko; custom text; inactive restore; no Unity rendering");
    }

    private static void CheckTarget(Assembly mod, ConstructorInfo expected)
    {
        var readInstructions = typeof(PatchProcessor).GetMethods(BindingFlags.Static | BindingFlags.Public)
            .Single(method => method.Name == "GetOriginalInstructions" &&
                method.GetParameters().Length == 2 && !method.GetParameters()[1].ParameterType.IsByRef);
        var resolver = mod.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic))
            .Where(method => method.IsDefined(typeof(HarmonyTargetMethod), inherit: false))
            .Single(method =>
            {
                var instructions = (IEnumerable<CodeInstruction>)readInstructions.Invoke(null, new object[] { method, null });
                return instructions.Any(instruction => instruction.opcode == OpCodes.Ldstr &&
                           Equals(instruction.operand, expected.DeclaringType.FullName)) &&
                       instructions.Any(instruction => instruction.operand is MethodInfo call &&
                           call.DeclaringType == typeof(AccessTools) && call.Name == nameof(AccessTools.DeclaredConstructor));
            });
        if (!Equals(resolver.Invoke(null, null), expected))
            throw new InvalidOperationException($"{resolver.DeclaringType.Name} did not resolve {expected}.");
    }
}

namespace SmartInventoryArrange
{
    internal sealed class UnifiedSettingsGui
    {
        public UnifiedSettingsGui() { }
        public UnifiedSettingsGui(ModConfig config) { }
    }

    internal static class RussianText
    {
        static RussianText() { }
    }
}
