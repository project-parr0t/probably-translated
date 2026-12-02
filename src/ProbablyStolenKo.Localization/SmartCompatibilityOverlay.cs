using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace ProbablyStolenKo
{
    internal sealed class SmartCompatibilityOverlay
    {
        internal const string TargetModId = "smart_inventory_arrange";
        private const string OwnerId = "probably-stolen-ko-localization.smart-compatibility";
        private const string PatchPreflight = "Patch preflight: ";
        private const string SchedulingPreflight = "Scheduling preflight";
        private const string RegistrationFailed = "Patch registration failed";
        private const string AccessToolsMismatch = "AccessTools returned a different or missing member while CLR metadata matched.";
        private const RegexOptions PatternOptions = RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture;
        private static readonly Regex FieldChanged = new Regex(
            @"\AField type changed: (?<member>[^\r\n]+?); expected (?<expected>[^\r\n]+?), found (?<found>[^\r\n]+)\.\z", PatternOptions);
        private static readonly Regex UniqueTarget = new Regex(
            @"\AExpected one (?<member>[^\r\n]+) target, found (?<count>[0-9]+)\.\z", PatternOptions);
        private static readonly Regex RightClickGate = new Regex(
            @"\ANative right-click option gate changed: expected one exact call, found (?<count>[0-9]+)\. Native menu preference unchanged\.\z", PatternOptions);
        private static readonly Regex SplitFactory = new Regex(
            @"\ANative split factory call changed; expected exactly one, found (?<count>[0-9]+)\. No split observation installed; room-making disabled\.\z", PatternOptions);
        private static readonly MethodInfo TranslateDetail = new HarmonyMethod(typeof(SmartCompatibilityOverlay), nameof(TranslateCompatibilityDetailForDisplay)).method;
        private static MethodInfo _copyText;
        private static MethodInfo _detailGetter;
        private Harmony _harmony;

        internal void Apply(LoadedMod loaded)
        {
            if (_harmony != null) return;
            if (loaded == null || loaded.Manifest == null || loaded.Manifest.ID != TargetModId || loaded.Assembly == null)
                throw new InvalidOperationException("Smart compatibility overlay requires its loaded target assembly.");
            if (_copyText != null || _detailGetter != null)
                throw new InvalidOperationException("Smart compatibility overlay is already owned by another instance.");

            var messages = ModReflect.FindType("SmartInventoryArrange.CompatibilityMessages");
            var diagnostic = ModReflect.FindType("SmartInventoryArrange.CompatDiagnostic");
            var copyText = (MethodInfo)ModReflect.Target(messages, "CopyText", new[] { typeof(IEnumerable<>).MakeGenericType(diagnostic) });
            var detailGetter = (MethodInfo)ModReflect.Target(diagnostic, "get_Detail", Type.EmptyTypes);
            if (copyText.DeclaringType != messages || !copyText.IsStatic || copyText.ReturnType != typeof(string) ||
                copyText.ContainsGenericParameters || detailGetter.DeclaringType != diagnostic || detailGetter.IsStatic ||
                detailGetter.ReturnType != typeof(string) || detailGetter.ContainsGenericParameters)
                throw new InvalidOperationException("Smart compatibility diagnostic signature changed.");

            var harmony = new Harmony(OwnerId);
            _copyText = copyText;
            _detailGetter = detailGetter;
            try
            {
                harmony.Patch(copyText, transpiler: new HarmonyMethod(typeof(SmartCompatibilityOverlay), nameof(TranslateCopiedDetail)));
                _harmony = harmony;
            }
            catch
            {
                try { harmony.UnpatchAll(harmony.Id); }
                finally { ClearTargetReferences(); }
                throw;
            }
        }

        internal void Restore()
        {
            if (_harmony == null) return;
            try { _harmony.UnpatchAll(_harmony.Id); }
            finally
            {
                _harmony = null;
                ClearTargetReferences();
            }
        }

        private static void ClearTargetReferences()
        {
            _copyText = null;
            _detailGetter = null;
        }

        private static IEnumerable<CodeInstruction> TranslateCopiedDetail(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            if (_copyText == null || _detailGetter == null || !__originalMethod.Equals(_copyText))
                throw new InvalidOperationException("Smart compatibility copy target changed.");
            var code = new List<CodeInstruction>(instructions);
            var detailIndex = -1;
            for (var i = 0; i < code.Count; i++)
            {
                if (!code[i].Calls(_detailGetter)) continue;
                if (detailIndex >= 0)
                    throw new InvalidOperationException("Smart compatibility copy must read Detail exactly once.");
                detailIndex = i;
            }
            // Bound CopyText IL_01e9 -> IL_01ee. Keep the original cause/exception gate and every other consumer intact.
            if (detailIndex < 0 || detailIndex + 1 >= code.Count ||
                code[detailIndex + 1].opcode != OpCodes.Callvirt ||
                !(code[detailIndex + 1].operand is MethodInfo append) ||
                append.DeclaringType != typeof(StringBuilder) || append.Name != nameof(StringBuilder.AppendLine))
                throw new InvalidOperationException("Smart compatibility Detail append layout changed.");
            code.Insert(detailIndex + 1, new CodeInstruction(OpCodes.Call, TranslateDetail));
            return code;
        }

        private static string TranslateCompatibilityDetailForDisplay(string originalDetail)
        {
            if (string.IsNullOrEmpty(originalDetail) || LocHelper.GetCurrentLocaleCode() != "ko") return originalDetail;
            if (originalDetail.StartsWith(PatchPreflight, StringComparison.Ordinal))
            {
                // Prepare adds the patch Type.Name; Disable alone appends the exception separator.
                var separator = originalDetail.IndexOf(": ", PatchPreflight.Length, StringComparison.Ordinal);
                if (separator < 0)
                    return originalDetail.Length == PatchPreflight.Length ? originalDetail :
                        "패치 사전 검사: " + originalDetail.Substring(PatchPreflight.Length);
                if (separator == PatchPreflight.Length) return originalDetail;
                return "패치 사전 검사: " + originalDetail.Substring(PatchPreflight.Length, separator - PatchPreflight.Length) +
                    ": " + TranslateAuthoredMessage(originalDetail.Substring(separator + 2));
            }
            if (originalDetail == SchedulingPreflight) return "작업 예약 사전 검사";
            if (originalDetail.StartsWith(SchedulingPreflight + ": ", StringComparison.Ordinal))
                return "작업 예약 사전 검사: " + TranslateAuthoredMessage(originalDetail.Substring(SchedulingPreflight.Length + 2));
            if (originalDetail == RegistrationFailed) return "패치 등록 실패";
            if (originalDetail.StartsWith(RegistrationFailed + ": ", StringComparison.Ordinal))
                return "패치 등록 실패: " + TranslateAuthoredMessage(originalDetail.Substring(RegistrationFailed.Length + 2));
            return TranslateAuthoredMessage(originalDetail);
        }

        private static string TranslateAuthoredMessage(string detail)
        {
            if (detail == AccessToolsMismatch)
                return "CLR 메타데이터는 일치하지만 AccessTools가 다른 멤버를 반환했거나 멤버를 찾지 못했습니다.";
            Match match;
            if (detail.StartsWith("Field type changed: ", StringComparison.Ordinal))
            {
                match = FieldChanged.Match(detail);
                if (match.Success)
                    return "필드 형식이 변경되었습니다: " + match.Groups["member"].Value + ". 예상 형식: " +
                        match.Groups["expected"].Value + ", 실제 형식: " + match.Groups["found"].Value + ".";
            }
            else if (detail.StartsWith("Expected one ", StringComparison.Ordinal))
            {
                match = UniqueTarget.Match(detail);
                if (match.Success)
                    return match.Groups["member"].Value + " 대상은 하나여야 하지만 " + match.Groups["count"].Value + "개를 찾았습니다.";
            }
            else if (detail.StartsWith("Native right-click option gate changed: ", StringComparison.Ordinal))
            {
                match = RightClickGate.Match(detail);
                if (match.Success)
                    return "기본 우클릭 옵션 검사 지점이 변경되었습니다. 정확히 일치하는 호출이 하나여야 하지만 " +
                        match.Groups["count"].Value + "개를 찾았습니다. 기본 메뉴 설정은 변경하지 않았습니다.";
            }
            else if (detail.StartsWith("Native split factory call changed; ", StringComparison.Ordinal))
            {
                match = SplitFactory.Match(detail);
                if (match.Success)
                    return "기본 분할 생성 함수의 호출이 변경되었습니다. 호출은 하나여야 하지만 " + match.Groups["count"].Value +
                        "개를 찾았습니다. 분할 감지를 설치하지 못해 자동 공간 확보 기능을 껐습니다.";
            }
            return detail;
        }
    }
}
