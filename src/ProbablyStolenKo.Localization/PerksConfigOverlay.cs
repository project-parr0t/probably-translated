using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ProbablyStolenKo
{
    internal sealed class PerksConfigOverlay
    {
        private const string WindowId = "mod_config:" + PerksFriendlyTalkOverlay.TargetModId;
        private static readonly IList<string> NumeralOptions = Array.AsReadOnly(new[] { "로마 숫자", "아라비아 숫자" });
        private Harmony _harmony;

        internal void Apply()
        {
            if (_harmony != null) return;
            var header = ModReflect.Target(typeof(CustomUIBuilder), nameof(CustomUIBuilder.AddHeader),
                new[] { typeof(string), typeof(string) });
            var dropdown = ModReflect.Target(typeof(CustomUIBuilder), nameof(CustomUIBuilder.AddDropdown),
                new[] { typeof(IList<string>), typeof(int), typeof(Action<int>), typeof(string) });
            var harmony = new Harmony("probably-stolen-ko-localization.perks-config");
            try
            {
                harmony.Patch(header, prefix: new HarmonyMethod(typeof(PerksConfigOverlay), nameof(BeforeHeader)));
                harmony.Patch(dropdown, prefix: new HarmonyMethod(typeof(PerksConfigOverlay), nameof(BeforeDropdown)));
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
            if (__instance.Handle.id != WindowId || LocHelper.GetCurrentLocaleCode() != "ko") return;
            if (__1 == "section_诊断" && __0 == "诊断") __0 = "진단";
            else if (__1 == "section_开局预设" && __0 == "开局预设") __0 = "시작 프리셋";
        }

        private static void BeforeDropdown(CustomUIBuilder __instance, ref IList<string> __0, string __3)
        {
            if (__3 != "dsp_preset_numerals" || __instance.Handle.id != WindowId ||
                LocHelper.GetCurrentLocaleCode() != "ko" || __0 == null || __0.Count != 2 ||
                __0[0] != "Roman" || __0[1] != "Arabic") return;

            // ModConfigWindow reads and saves the original enum strings by selected index.
            __0 = NumeralOptions;
        }
    }
}
