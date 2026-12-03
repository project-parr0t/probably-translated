using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;

internal static class Program
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static string Locale = "ko";
    private static bool LocalePrefix(ref string __result) { __result = Locale; return false; }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    // Same embedded-Mono runner as HarmonyCompatibility: MOD_DLL MANAGED_DIR HARMONY_DLL SMOKERS_DLL.
    // Only the locale and running-mod registrations are fixtures. Apply, ModReflect, native resolvers,
    // real Harmony emission, native GameItemElement setters/getters, and Restore are not substituted.
    private static void Main(string[] args)
    {
        if (args.Length != 4) throw new ArgumentException("Expected MOD_DLL MANAGED_DIR HARMONY_DLL SMOKERS_DLL");
        Require(Type.GetType("Mono.Runtime") != null, "Use the game's embedded Mono.");
        Require(string.Equals(typeof(Harmony).Assembly.Location, args[2], StringComparison.OrdinalIgnoreCase), "Unexpected Harmony library.");
        var overlay = Assembly.LoadFrom(args[0]);
        var source = Assembly.LoadFrom(args[3]);
        var adapter = overlay.GetType("ProbablyStolenKo.SmokersDisplayOverlay", true);
        var ownerId = "probably-stolen-ko-localization";
        var owner = Registration(ownerId, overlay, Path.GetDirectoryName(args[0]));
        owner.Manifest.Prerequisites.Add("ProbablySmokers");
        var smokers = Registration("ProbablySmokers", source, Path.GetDirectoryName(args[3]));
        Require(smokers.PaperSprites.Count == 0 && smokers.Sprites.Count == 0, "Start before native texture loading.");
        var mods = (List<LoadedMod>)typeof(ModLoader).GetField("mods", All).GetValue(null);
        var savedMods = mods.ToArray();
        var assemblies = (HashSet<string>)typeof(ModLoader).GetField("gameAssemblyNames", All).GetValue(null);
        var savedAssemblies = assemblies.ToArray();
        var locale = new Harmony("probably-translated.tests.smokers-startup.locale");
        object instance = null;
        try
        {
            mods.Clear(); mods.Add(owner); mods.Add(smokers);
            foreach (var path in System.IO.Directory.GetFiles(args[1], "*.dll")) assemblies.Add(Path.GetFileNameWithoutExtension(path));
            locale.Patch(AccessTools.DeclaredMethod(typeof(LocHelper), nameof(LocHelper.GetCurrentLocaleCode)), prefix: new HarmonyMethod(typeof(Program), nameof(LocalePrefix)));
            locale.Patch(source.GetType("ProbablySmokers.Loc", true).GetMethod("get_Code", All), prefix: new HarmonyMethod(typeof(Program), nameof(LocalePrefix)));
            CheckNativeLighterTranslation(overlay, source);
            instance = Activator.CreateInstance(adapter, All & ~BindingFlags.Static, null, Array.Empty<object>(), null);
            // Warm the real tooltip name consumer before Apply: late patches of get_name alone miss inlined reads.
            var item = (GameItem)FormatterServices.GetUninitializedObject(typeof(GameItemElement));
            typeof(GameItem).GetProperty(nameof(GameItem.identifier)).SetValue(item, "ps_lighter", null);
            item.SetName("Lighter");
            var tags = new TagSystem();
            item.state = tags; item.modifiedState = tags;
            var name = typeof(GameItem).GetMethod(nameof(GameItem.GetDisplayName), new[] { typeof(bool) });
            var raw = typeof(GameItem).GetField("<name>k__BackingField", All);
            var plainName = new object[] { false };
            var customAwareName = new object[] { true };
            Require((string)name.Invoke(item, plainName) == "Lighter", "Native pre-patch display name differs from the reported input.");
            adapter.GetMethod("Apply", All).Invoke(instance, new object[] { smokers });
            foreach (var code in new[] { "ko", "en", "ko" })
            {
                Locale = code;
                Require((string)name.Invoke(item, plainName) == (code == "ko" ? "라이터" : "Lighter"), "Prewarmed tooltip name consumer was not translated after Apply.");
                Require((string)name.Invoke(item, customAwareName) == (code == "ko" ? "라이터" : "Lighter"), "Custom-aware name consumer differs without a custom name.");
                Require((string)raw.GetValue(item) == "Lighter" && item.identifier == "ps_lighter" && item.identifierName == null, "Stored native name/ID or unset display identifier changed.");
            }
            var customName = new TagState("CUSTOM_NAME_TAG");
            customName.valueString = "Lighter";
            customName.Enable(); tags.dict.Add("CUSTOM_NAME_TAG", customName);
            Require((string)name.Invoke(item, customAwareName) == "Lighter", "Player-assigned name matching the native name was translated.");
            Require((string)name.Invoke(item, plainName) == "라이터", "Ignoring the custom-name branch did not localize the native title.");
            customName.valueString = "My lighter";
            Require((string)name.Invoke(item, customAwareName) == "My lighter", "Player-assigned custom name was changed.");
            tags.dict.Remove("CUSTOM_NAME_TAG");
            typeof(GameItem).GetProperty(nameof(GameItem.identifier)).SetValue(item, "ps_lighter_extra", null);
            Require((string)name.Invoke(item, plainName) == "Lighter", "Unrelated item identifier was localized.");
            typeof(GameItem).GetProperty(nameof(GameItem.identifier)).SetValue(item, "ps_lighter", null);
            // Actual resolvers legitimately return null before the mod's textures have loaded.
            Require(ReferenceEquals(PaperAssets.FromMod("ProbablySmokers", "lucky_card_big"), null), "Unexpected preloaded paper sprite.");
            var custom = (CustomUIManager)FormatterServices.GetUninitializedObject(typeof(CustomUIManager));
            Require(ReferenceEquals(custom.GetModSprite("ProbablySmokers", "lucky_card_big", true), null), "Unexpected preloaded custom-UI sprite.");
            Require((string)name.Invoke(item, plainName) == "라이터", "Absent image resolver result disabled text translation.");
            // Opaque native Sprite identity only; no pixel decoding or fake rendering.
            var originalSprite = (UnityEngine.Sprite)FormatterServices.GetUninitializedObject(typeof(UnityEngine.Sprite));
            smokers.PaperSprites.Add("lucky_card_big", originalSprite);
            foreach (var code in new[] { "ko", "en", "ko" })
            {
                Locale = code;
                Require(ReferenceEquals(PaperAssets.FromMod("ProbablySmokers", "lucky_card_big"), originalSprite), "Paper image identity was replaced.");
                Require(ReferenceEquals(custom.GetModSprite("ProbablySmokers", "lucky_card_big", true), originalSprite), "Custom UI image identity was replaced.");
                Require((string)name.Invoke(item, plainName) == (code == "ko" ? "라이터" : "Lighter"), "Text translation changed while preserving native images.");
            }
            adapter.GetMethod("Restore", All).Invoke(instance, null);
            instance = null;
            Require((string)name.Invoke(item, plainName) == "Lighter", "Restore left the display-name projection active.");
            Console.WriteLine("smokers-startup=ok prewarmed native GetDisplayName; real Apply before textures; Lighter ko/en/ko; raw names/IDs; original image identity; Restore; harmony=" + typeof(Harmony).Assembly.GetName().Version);
            Console.WriteLine("Limits: explicit mod-registration/locale fixtures; no Unity image decoding, rendering, gameplay or save loading.");
        }
        catch (TargetInvocationException error) when (error.InnerException != null)
        {
            throw error.InnerException;
        }
        finally
        {
            if (instance != null) adapter.GetMethod("Restore", All).Invoke(instance, null);
            locale.UnpatchAll(locale.Id);
            mods.Clear(); mods.AddRange(savedMods);
            assemblies.Clear(); foreach (var name in savedAssemblies) assemblies.Add(name);
        }
    }

    private static void CheckNativeLighterTranslation(Assembly overlay, Assembly source)
    {
        Type Bridge(string name) => overlay.GetType("ProbablyStolenKo." + name, true);
        object Property(object value, string name) => value.GetType().GetProperty(name, All).GetValue(value, null);
        var payload = File.ReadAllText(Path.Combine(Path.GetDirectoryName(overlay.Location), "managed-ko-runtime.json"));
        var catalog = Bridge("ManagedLiteralCatalog").GetMethod("Parse", All).Invoke(null, new object[] { payload });
        var target = ((IDictionary)Property(catalog, "Targets"))["ProbablySmokers"];
        var entries = Property(((IList)Property(target, "Routes"))[0], "Entries");
        var routes = (IDictionary)Bridge("ManagedLiteralOverlay").GetField("ArgumentBindingRoutes", All).GetValue(null);
        var bindings = (IEnumerable)Bridge("GeneratedManagedBindings").GetMethod("Create", All).Invoke(null, new object[] { "ProbablySmokers" });
        var native = source.GetType("ProbablySmokers.Loc", true);
        var two = (Func<string, string, string>)native.GetMethod("T", All, null, new[] { typeof(string), typeof(string) }, null).CreateDelegate(typeof(Func<string, string, string>));
        var three = (Func<string, string, string, string>)native.GetMethod("T", All, null, new[] { typeof(string), typeof(string), typeof(string) }, null).CreateDelegate(typeof(Func<string, string, string, string>));
        var unknownBefore = two("proof-unknown-key", "Unknown native text");
        var harmony = new Harmony("probably-translated.tests.smokers-native-lighter");
        var added = new List<int>();
        try
        {
            foreach (var binding in bindings)
            {
                if ((int)Property(binding, "RouteIndex") != 0) continue;
                var id = (int)Property(binding, "Id");
                routes.Add(id, Activator.CreateInstance(routes.GetType().GetGenericArguments()[1], new[] { (object)0, entries }));
                added.Add(id);
                var patchType = (Type)Property(binding, "PatchType");
                var original = (MethodBase)patchType.GetMethod("TargetMethod", All).Invoke(null, null);
                harmony.Patch(original, postfix: new HarmonyMethod(patchType.GetMethod((string)Property(binding, "PatchMethodName"), All)));
            }
            Require(two("打火机", "Lighter") == "라이터", "Actual two-argument Loc.T lacks the lighter translation.");
            Require(three("打火机", "Lighter", "Зажигалка") == "라이터", "Actual three-argument Loc.T lacks the lighter translation.");
            Require(two("proof-unknown-key", "Unknown native text") == unknownBefore, "Unknown source key behavior changed.");
            var item = (GameItem)FormatterServices.GetUninitializedObject(typeof(GameItemElement));
            typeof(GameItem).GetProperty(nameof(GameItem.identifier)).SetValue(item, "ps_lighter", null);
            item.SetName(two("打火机", "Lighter"));
            Require(item.name == "라이터" && item.GetDisplayName(false) == "라이터", "Native translated producer did not reach stored item/tooltip name without the display overlay.");
            Require(item.identifier == "ps_lighter" && item.identifierName == null, "String-based native factory ID contract was altered.");
            Console.WriteLine("native-lighter-translation=ok real generated Loc.T bindings, both overloads, native SetName/GetDisplayName without display overlay; unknown key preserved");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            foreach (var id in added) routes.Remove(id);
        }
    }

    private static LoadedMod Registration(string id, Assembly assembly, string folder)
    {
        return new LoadedMod
        {
            Manifest = new ModManifest { ID = id, Name = id },
            Assembly = assembly,
            FolderPath = folder,
            DllPath = assembly.Location,
            IsEnabled = true,
            Instance = (IMod)FormatterServices.GetUninitializedObject(assembly.GetTypes().Single(type => !type.IsAbstract && typeof(IMod).IsAssignableFrom(type)))
        };
    }
}
