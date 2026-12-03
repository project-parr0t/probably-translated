using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ProbablyStolenKo
{
    internal sealed class PerksDialogueContextOverlay
    {
        private const string ModId = "traits_probably_fun";
        private const string FirstPhoneLine = "dsp_former_assistant_call_1";
        private const string SecondPhoneLine = "dsp_former_assistant_call_2";
        private const string FarewellKey = "dsp_byproduct_return_done";
        private const string TierAskKey = "dsp_sp_tier_ask";
        private const string TierDoneKey = "dsp_sp_tier_done";
        private static readonly string[] TypeNames =
        {
            "TraitsProbablyFun.FormerAssistant",
            "TraitsProbablyFun.Byproduct",
            "TraitsProbablyFun.StablePartnership+PhoneOrderBlockedPatch",
            "TraitsProbablyFun.StablePartnership+Supplier",
            "TraitsProbablyFun.Txt"
        };
        private static readonly Type[] GetSignature = { typeof(string) };
        private static readonly Type[] FormatSignature = { typeof(string), typeof(object[]) };
        private static readonly Type[] SetTextSignature = { typeof(string), typeof(string) };

        // Immutable native bindings while installed, never ambient dialogue/supplier state.
        private static Func<string, string> _nativeGet;
        private static Func<string, object[], string> _nativeFormat;
        private static MethodBase _getMethod;
        private static MethodBase _formatMethod;
        private static MethodBase _setTextMethod;
        private Harmony _harmony;

        internal void Apply()
        {
            if (_harmony != null) return;
            var loaded = false;
            foreach (var mod in ModLoader.Mods)
                if (mod.IsEnabled && mod.Assembly != null && mod.Manifest?.ID == ModId)
                {
                    loaded = true;
                    break;
                }
            if (!loaded) return;

            var types = new Dictionary<string, Type>(TypeNames.Length, StringComparer.Ordinal);
            foreach (var name in TypeNames) types.Add(name, null);
            foreach (var type in ModReflect.Types(ModId))
            {
                if (type.FullName == null || !types.TryGetValue(type.FullName, out var previous)) continue;
                if (previous != null && previous != type)
                    throw new InvalidOperationException("Ambiguous Perks dialogue type: " + type.FullName);
                types[type.FullName] = type;
            }
            foreach (var name in TypeNames)
                if (types[name] == null)
                    throw new InvalidOperationException("Missing Perks dialogue type: " + name);

            var former = ModReflect.Target(types[TypeNames[0]], "BuildDialog", new[] { typeof(StorePhoneClient) });
            var byproduct = ModReflect.Target(types[TypeNames[1]], "CreateSecondVisitClient",
                new[] { typeof(string), typeof(StoreClient), typeof(string), typeof(string) });
            var tier = ModReflect.Target(types[TypeNames[2]], "BuildTierDialog",
                new[] { typeof(string), types[TypeNames[3]], typeof(StorePhoneClient) });
            var harmony = new Harmony("probably-stolen-ko-localization.perks-dialogue-context");
            try
            {
                _getMethod = ModReflect.Target(types[TypeNames[4]], "Get", GetSignature);
                _formatMethod = ModReflect.Target(types[TypeNames[4]], "Fmt", FormatSignature);
                _setTextMethod = ModReflect.Target(typeof(Dialogue), nameof(Dialogue.SetText), SetTextSignature);
                _nativeGet = ModReflect.StaticMethod<Func<string, string>>(types[TypeNames[4]], "Get");
                _nativeFormat = ModReflect.StaticMethod<Func<string, object[], string>>(types[TypeNames[4]], "Fmt");
                harmony.Patch(former, transpiler: new HarmonyMethod(typeof(PerksDialogueContextOverlay), nameof(TranspileFormerAssistant)));
                harmony.Patch(byproduct, transpiler: new HarmonyMethod(typeof(PerksDialogueContextOverlay), nameof(TranspileByproduct)));
                harmony.Patch(tier, transpiler: new HarmonyMethod(typeof(PerksDialogueContextOverlay), nameof(TranspileTier)));
                _harmony = harmony;
            }
            catch
            {
                harmony.UnpatchAll(harmony.Id);
                ClearBindings();
                throw;
            }
        }

        internal void Restore()
        {
            if (_harmony == null) return;
            _harmony.UnpatchAll(_harmony.Id);
            _harmony = null;
            ClearBindings();
        }

        private static void ClearBindings()
        {
            _nativeGet = null;
            _nativeFormat = null;
            _getMethod = null;
            _formatMethod = null;
            _setTextMethod = null;
        }

        private static IEnumerable<CodeInstruction> TranspileFormerAssistant(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var first = UniqueKey(code, FirstPhoneLine);
            var second = UniqueKey(code, SecondPhoneLine);
            RequireCall(code, first + 1, _getMethod);
            RequireCall(code, first + 2, _setTextMethod);
            RequireCall(code, second + 1, _getMethod);
            RequireCall(code, second + 2, _setTextMethod);
            if (first == 0 || second <= first || !IsLocalLoad(code[first - 1]) ||
                code[second - 1].opcode != OpCodes.Ldstr || !Equals(code[second - 1].operand, "PLAYER"))
                throw new InvalidOperationException("Perks phone speaker argument shape changed.");

            // Reuse the doctor's already-localized V_1, rather than doing another lookup.
            var doctor = new CodeInstruction(code[first - 1].opcode, code[first - 1].operand);
            // Leave both original SetText calls intact; alter only their speaker expressions.
            InsertArgument(code, second, CodeInstruction.Call(typeof(PerksDialogueContextOverlay), nameof(DoctorSpeaker)));
            InsertArgument(code, second, doctor);
            InsertArgument(code, first, CodeInstruction.Call(typeof(PerksDialogueContextOverlay), nameof(PlayerSpeaker)));
            return code;
        }

        private static IEnumerable<CodeInstruction> TranspileByproduct(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var key = UniqueKey(code, FarewellKey);
            RequireCall(code, key + 1, _getMethod);
            RequireCall(code, key + 2, _setTextMethod);
            ReplaceCall(code[key + 1], nameof(GetFarewell));
            InsertArgument(code, key + 1, new CodeInstruction(OpCodes.Ldarg_0));
            return code;
        }

        private static IEnumerable<CodeInstruction> TranspileTier(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var ask = UniqueKey(code, TierAskKey);
            var done = UniqueKey(code, TierDoneKey);
            var askCall = FindFormatCall(code, ask + 1, done);
            var doneCall = FindFormatCall(code, done + 1, code.Count);
            RequireCall(code, askCall + 1, _setTextMethod);
            RequireCall(code, doneCall + 1, _setTextMethod);
            // The key and original object[] are still on the stack; format exactly once.
            ReplaceCall(code[doneCall], nameof(FormatTier));
            InsertArgument(code, doneCall, new CodeInstruction(OpCodes.Ldarg_1));
            ReplaceCall(code[askCall], nameof(FormatTier));
            InsertArgument(code, askCall, new CodeInstruction(OpCodes.Ldarg_1));
            return code;
        }

        private static int UniqueKey(List<CodeInstruction> code, string key)
        {
            var found = -1;
            for (var i = 0; i < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Ldstr || !Equals(code[i].operand, key)) continue;
                if (found >= 0) throw new InvalidOperationException("Repeated Perks dialogue key: " + key);
                found = i;
            }
            if (found < 0) throw new InvalidOperationException("Missing Perks dialogue key: " + key);
            return found;
        }

        private static int FindFormatCall(List<CodeInstruction> code, int start, int end)
        {
            var found = -1;
            for (var i = start; i < end; i++)
            {
                if (!IsCall(code[i], _formatMethod)) continue;
                if (found >= 0) throw new InvalidOperationException("Repeated Perks tier format call.");
                found = i;
            }
            if (found < 0) throw new InvalidOperationException("Missing Perks tier format call.");
            return found;
        }

        private static bool IsCall(CodeInstruction instruction, MethodBase method) =>
            method != null && (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
            Equals(instruction.operand, method);

        private static void RequireCall(List<CodeInstruction> code, int index, MethodBase method)
        {
            if (index >= code.Count || !IsCall(code[index], method))
                throw new InvalidOperationException("Perks dialogue callsite changed.");
        }

        private static bool IsLocalLoad(CodeInstruction instruction) =>
            instruction.opcode == OpCodes.Ldloc || instruction.opcode == OpCodes.Ldloc_S ||
            instruction.opcode == OpCodes.Ldloc_0 || instruction.opcode == OpCodes.Ldloc_1 ||
            instruction.opcode == OpCodes.Ldloc_2 || instruction.opcode == OpCodes.Ldloc_3;

        private static void ReplaceCall(CodeInstruction instruction, string helper)
        {
            instruction.opcode = OpCodes.Call;
            instruction.operand = new HarmonyMethod(typeof(PerksDialogueContextOverlay), helper).method;
        }

        private static void InsertArgument(List<CodeInstruction> code, int index, CodeInstruction argument)
        {
            var call = code[index];
            argument.MoveLabelsFrom(call);
            // Entry boundaries precede inserted evaluation; end boundaries stay on the original instruction.
            for (var i = 0; i < call.blocks.Count;)
            {
                if (call.blocks[i].blockType == ExceptionBlockType.EndExceptionBlock) { i++; continue; }
                argument.blocks.Add(call.blocks[i]);
                call.blocks.RemoveAt(i);
            }
            code.Insert(index, argument);
        }

        private static string PlayerSpeaker(string speaker) =>
            LocHelper.GetCurrentLocaleCode() == "ko" ? "PLAYER" : speaker;

        private static string DoctorSpeaker(string speaker, string doctor) =>
            LocHelper.GetCurrentLocaleCode() == "ko" ? doctor : speaker;

        private static string GetFarewell(string key, string supplier)
        {
            if (LocHelper.GetCurrentLocaleCode() == "ko")
            {
                switch (supplier)
                {
                    case "brewer":
                    case "pharma": return "물건은 여기까지입니다. 그럼 가 보겠습니다.";
                    case "chemist":
                    case "miner": return "물건은 여기까지야. 그럼 갈게.";
                }
            }
            return _nativeGet(key);
        }

        private static string FormatTier(string key, object[] arguments, object supplier)
        {
            if (LocHelper.GetCurrentLocaleCode() != "ko") return _nativeFormat(key, arguments);
            var prefix = ModReflect.Get<string>(supplier, "KeyPrefix");
            string template;
            if (key == TierAskKey)
            {
                switch (prefix)
                {
                    case "dsp_sp_redimp": template = "지금은 매번 「{0}」으로 보내 드리고 있습니다. 변경하시겠습니까?"; break;
                    case "dsp_sp_ashish":
                    case "dsp_sp_caulson":
                    case "dsp_sp_dale": template = "지금은 매번 「{0}」으로 보내고 있어. 바꿀 거야?"; break;
                    default: return _nativeFormat(key, arguments);
                }
            }
            else if (key == TierDoneKey)
            {
                switch (prefix)
                {
                    case "dsp_sp_redimp": template = "알겠습니다. 앞으로는 매번 「{0}」으로 보내 드리겠습니다."; break;
                    case "dsp_sp_ashish": template = "좋아, 앞으로는 매번 「{0}」으로 보낼게."; break;
                    case "dsp_sp_caulson": template = "좋아, 앞으로는 매번 「{0}」으로 보내지."; break;
                    case "dsp_sp_dale": template = "알았어. 앞으로는 매번 「{0}」으로 보낼게."; break;
                    default: return _nativeFormat(key, arguments);
                }
            }
            else return _nativeFormat(key, arguments);
            // Match Txt.Fmt's malformed-format fallback without a second array or format pass.
            try { return string.Format(template, arguments); }
            catch { return template; }
        }
    }
}
