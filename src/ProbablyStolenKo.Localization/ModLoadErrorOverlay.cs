using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ProbablyStolenKo
{
    // Installed before target activation: a failed PatchAll need not leave an enabled mod or assembly.
    internal sealed class ModLoadErrorOverlay
    {
        private const string Owner = "probably-stolen-ko-localization.mod-load-error";
        private const string DescriptionPrefix = "InvalidOperationException: ";
        private static FieldInfo _loadErrorField;
        private static MethodInfo _projectLoadError;
        private Harmony _harmony;

        internal void Apply()
        {
            if (_harmony != null) return;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            var renderer = typeof(ModUIManager).GetMethod("LoadErrorLine", flags, null,
                new[] { typeof(LoadedMod) }, null);
            if (renderer == null || renderer.ReturnType != typeof(string))
                throw new MissingMethodException(typeof(ModUIManager).FullName, "LoadErrorLine(LoadedMod)");
            _loadErrorField = typeof(LoadedMod).GetField(nameof(LoadedMod.LoadError));
            _projectLoadError = typeof(ModLoadErrorOverlay).GetMethod(nameof(ProjectLoadError), flags);
            var harmony = new Harmony(Owner);
            try
            {
                harmony.Patch(renderer, transpiler: new HarmonyMethod(typeof(ModLoadErrorOverlay), nameof(ProjectHumanRead)));
                _harmony = harmony;
            }
            catch
            {
                try { harmony.UnpatchAll(Owner); }
                finally { ClearReferences(); }
                throw;
            }
        }

        internal void Restore()
        {
            if (_harmony == null) return;
            try { _harmony.UnpatchAll(Owner); }
            finally
            {
                _harmony = null;
                ClearReferences();
            }
        }

        private static void ClearReferences()
        {
            _loadErrorField = null;
            _projectLoadError = null;
        }

        private static IEnumerable<CodeInstruction> ProjectHumanRead(IEnumerable<CodeInstruction> instructions)
        {
            // SHA725cb999 native LoadErrorLine: IL001B ldarg.0; IL001C ldfld LoadError;
            // IL0021 stelem.ref; IL0022 GetLocalizedUI("ui_mods_issue_load_failed", args).
            // GetModIssue feeds RefreshRowIssues -> warningTooltip.text -> SetAndShowTooltip.
            // ShowMod's IL049B read is a prerequisite null test, NOT human text; leave it alone.
            var code = new List<CodeInstruction>(instructions);
            var read = -1;
            for (var i = 0; i < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Ldfld || !Equals(code[i].operand, _loadErrorField)) continue;
                if (read != -1 || i == 0 || i + 1 >= code.Count ||
                    code[i - 1].opcode != OpCodes.Ldarg_0 || code[i + 1].opcode != OpCodes.Stelem_Ref)
                    throw new InvalidOperationException("Native human load-error read changed.");
                read = i;
            }
            if (read == -1 || _loadErrorField == null || _projectLoadError == null)
                throw new InvalidOperationException("Native human load-error read missing.");
            // Keep the instruction's labels and exception blocks, and the original LoadedMod stack value.
            code[read].opcode = OpCodes.Call;
            code[read].operand = _projectLoadError;
            return code;
        }

        private static string ProjectLoadError(LoadedMod mod)
        {
            var raw = mod.LoadError;
            if (raw == null || mod.Manifest == null || mod.Manifest.ID != "agri_expansion" ||
                LocHelper.GetCurrentLocaleCode() != "ko" ||
                !raw.StartsWith(DescriptionPrefix, StringComparison.Ordinal)) return raw;

            // Approved agri-EX-3918-2 / agri-EX-3998-2. Never touch IDs, causes, or stored errors.
            var projected = ProjectDescription(raw, "Native gun assembly changed", "기본 총기 조립 구조가 변경되었습니다");
            return ReferenceEquals(projected, raw)
                ? ProjectDescription(raw, "Unexpected native inheritance selection", "기본 유전 형질 선택 구조가 예상과 다릅니다")
                : projected;
        }

        private static string ProjectDescription(string raw, string source, string korean)
        {
            var start = DescriptionPrefix.Length;
            if (raw.Length < start + source.Length ||
                string.CompareOrdinal(raw, start, source, 0, source.Length) != 0) return raw;
            var end = start + source.Length;
            // Exact message or separately delimited diagnostic suffix, not a longer external message.
            if (end != raw.Length && raw[end] != '\r' && raw[end] != '\n' && raw[end] != ';' &&
                !(raw[end] == ' ' && end + 1 < raw.Length && (raw[end + 1] == '(' || raw[end + 1] == '['))) return raw;
            return DescriptionPrefix + korean + raw.Substring(end);
        }
    }
}
