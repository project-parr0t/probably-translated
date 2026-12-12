using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ProbablyStolenKo
{
    internal sealed class ModConfigDisplayOverlay
    {
        private const string PerksWindowId = "mod_config:" + PerksFriendlyTalkOverlay.TargetModId;
        private const string SmartWindowId = "mod_config:smart_inventory_arrange";
        private const string KoreanWindowId = "mod_config:korean_translation_rnin";
        private const string PurchaseWindowId = "mod_config:purchase_stay_counter";
        private const string BrewingWindowId = "mod_config:vanilla_based_brewing_expansion";
        private const string FenceWindowId = "mod_config:upper.blackglove";
        private static readonly IList<string> NumeralOptions = Array.AsReadOnly(new[] { "로마 숫자", "아라비아 숫자" });
        private static readonly IList<string> ArrangeModeOptions = Array.AsReadOnly(new[] { "스마트 정리", "배치 유지" });
        private static readonly IList<string> ArrangeScopeOptions = Array.AsReadOnly(new[] { "열린 컨테이너 전체", "마우스 아래 컨테이너" });
        private Harmony _harmony;

        internal static bool Supports(string modId)
        {
            return modId == PerksFriendlyTalkOverlay.TargetModId || modId == "smart_inventory_arrange" ||
                modId == "korean_translation_rnin" || modId == "purchase_stay_counter" ||
                modId == "vanilla_based_brewing_expansion" || modId == "upper.blackglove";
        }

        internal void Apply()
        {
            if (_harmony != null) return;
            var header = ModReflect.Target(typeof(CustomUIBuilder), nameof(CustomUIBuilder.AddHeader),
                new[] { typeof(string), typeof(string) });
            var dropdown = ModReflect.Target(typeof(CustomUIBuilder), nameof(CustomUIBuilder.AddDropdown),
                new[] { typeof(IList<string>), typeof(int), typeof(Action<int>), typeof(string) });
            var harmony = new Harmony("probably-stolen-ko-localization.mod-config-display");
            try
            {
                harmony.Patch(header, prefix: new HarmonyMethod(typeof(ModConfigDisplayOverlay), nameof(BeforeHeader)));
                harmony.Patch(dropdown, prefix: new HarmonyMethod(typeof(ModConfigDisplayOverlay), nameof(BeforeDropdown)));
                _harmony = harmony;
            }
            catch
            {
                harmony.UnpatchAll(harmony.Id);
                throw;
            }
        }

        internal void Restore()
        {
            if (_harmony == null) return;
            _harmony.UnpatchAll(_harmony.Id);
            _harmony = null;
        }

        private static void BeforeHeader(CustomUIBuilder __instance, ref string __0, string __1)
        {
            var windowId = __instance.Handle.id;
            if (windowId != PerksWindowId && windowId != SmartWindowId && windowId != KoreanWindowId &&
                windowId != PurchaseWindowId && windowId != BrewingWindowId && windowId != FenceWindowId) return;
            if (LocHelper.GetCurrentLocaleCode() != "ko") return;
            if (windowId == PerksWindowId)
            {
                if (__1 == "section_诊断" && __0 == "诊断") __0 = "진단";
                else if (__1 == "section_开局预设" && __0 == "开局预设") __0 = "시작 프리셋";
                else if (__1 == "section_内部存档（请勿手动修改）" && __0 == "内部存档（请勿手动修改）") __0 = "내부 저장 데이터(직접 수정하지 마세요)";
            }
            else if (windowId == SmartWindowId)
            {
                if (__1 == "section_Arrangement" && __0 == "Arrangement") __0 = "정리";
                else if (__1 == "section_Shortcuts" && __0 == "Shortcuts") __0 = "단축키";
                else if (__1 == "section_Diagnostics" && __0 == "Diagnostics") __0 = "진단";
            }
            else if (windowId == PurchaseWindowId)
            {
                if (__1 == "section_General" && __0 == "General") __0 = "일반";
            }
            else if (windowId == BrewingWindowId)
            {
                if (__1 == "section_Brewing Recipes" && __0 == "Brewing Recipes") __0 = "양조 레시피";
                else if (__1 == "section_Brewing Options" && __0 == "Brewing Options") __0 = "양조 설정";
            }
            else if (windowId == FenceWindowId)
            {
                if (__1 == "section_上层区黑手套" && __0 == "上层区黑手套") __0 = "상층 구역의 검은 장갑";
                else if (__1 == "section_开发者（测试用）" && __0 == "开发者（测试用）") __0 = "개발자 (테스트용)";
            }
            else if (__1 == "section_Font" && __0 == "Font") __0 = "글꼴";
        }

        private static void BeforeDropdown(CustomUIBuilder __instance, ref IList<string> __0, string __3)
        {
            if (__0 == null || __0.Count != 2) return;
            var windowId = __instance.Handle.id;
            if (windowId != PerksWindowId && windowId != SmartWindowId) return;
            if (LocHelper.GetCurrentLocaleCode() != "ko") return;

            // ModConfigWindow reads and saves the original enum strings by selected index.
            if (windowId == PerksWindowId && __3 == "dsp_preset_numerals" && __0[0] == "Roman" && __0[1] == "Arabic")
                __0 = NumeralOptions;
            else if (windowId == SmartWindowId && __3 == "ArrangeShortcutMode" && __0[0] == "Smart" && __0[1] == "Preserve")
                __0 = ArrangeModeOptions;
            else if (windowId == SmartWindowId && __3 == "ArrangeShortcutScope" && __0[0] == "AllOpen" && __0[1] == "UnderMouse")
                __0 = ArrangeScopeOptions;
        }
    }
}
