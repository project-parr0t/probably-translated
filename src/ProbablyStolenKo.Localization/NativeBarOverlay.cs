using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenKo
{
    internal sealed class NativeBarOverlay
    {
        internal const string TargetModId = "tank.nativebar";
        private const string HarmonyId = "probably-stolen-ko-localization.nativebar";
        private static IReadOnlyDictionary<string, string> _replacements;
        [ThreadStatic] private static int _insertionsApplyDepth;
        private Harmony _harmony;

        internal void Apply(IReadOnlyDictionary<string, string> replacements)
        {
            if (_harmony != null || replacements == null || replacements.Count == 0) return;
            var harmony = new Harmony(HarmonyId);
            try
            {
                _replacements = replacements;
                var encounter = ModReflect.Target("TankNativeBar.StoryboardText", "Encounter", new[] { typeof(string) });
                if (encounter != null)
                    harmony.Patch(encounter, postfix: new HarmonyMethod(typeof(NativeBarOverlay), nameof(AfterEncounter)));
                var resolve = ModReflect.Target("TankNativeBar.StoryboardText", "Resolve", new[] { typeof(string), typeof(string) });
                if (resolve != null)
                    harmony.Patch(resolve, postfix: new HarmonyMethod(typeof(NativeBarOverlay), nameof(AfterTranslate)));
                var authored = ModReflect.Target("TankNativeBar.StoryboardText", "Authored", new[] { typeof(string) });
                if (authored != null)
                    harmony.Patch(authored, postfix: new HarmonyMethod(typeof(NativeBarOverlay), nameof(AfterTranslate)));
                var insertions = ModReflect.Target("TankNativeBar.StoryboardText", "Insertions", new[] { typeof(string) });
                if (insertions != null)
                    harmony.Patch(insertions, postfix: new HarmonyMethod(typeof(NativeBarOverlay), nameof(AfterInsertions)));
                var translate = ModReflect.Target("TankNativeBar.LocalizedText", "Translate", new[] { typeof(string), typeof(bool), typeof(int) });
                if (translate != null)
                    harmony.Patch(translate, postfix: new HarmonyMethod(typeof(NativeBarOverlay), nameof(AfterTranslate)));
                var apply = ModReflect.Target("TankNativeBar.StoryboardVisitInsertions", "Apply", null);
                if (apply != null)
                    harmony.Patch(apply,
                        prefix: new HarmonyMethod(typeof(NativeBarOverlay), nameof(BeforeInsertionsApply)),
                        finalizer: new HarmonyMethod(typeof(NativeBarOverlay), nameof(AfterInsertionsApply)));
                var modCreate = ModReflect.Target("TankNativeBar.ModDialogue", "Create", new[] { typeof(string), typeof(string) });
                if (modCreate != null)
                    harmony.Patch(modCreate, postfix: new HarmonyMethod(typeof(NativeBarOverlay), nameof(AfterModDialogueCreate)));
                _harmony = harmony;
            }
            catch
            {
                harmony.UnpatchAll(HarmonyId);
                _replacements = null;
                throw;
            }
        }

        internal void Restore()
        {
            if (_harmony == null) return;
            _harmony.UnpatchAll(HarmonyId);
            _harmony = null;
            _replacements = null;
        }

        private static bool IsKoreanLocale()
        {
            var code = LocHelper.GetCurrentLocaleCode();
            return code != null && code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
        }

        private static void AfterTranslate(ref string __result)
        {
            if (__result == null || _replacements == null || !IsKoreanLocale()) return;
            string ko;
            if (_replacements.TryGetValue(__result, out ko))
                __result = ko;
        }

        private static void AfterEncounter(ref JObject __result)
        {
            if (__result == null || _replacements == null || !IsKoreanLocale()) return;
            var clone = (JObject)__result.DeepClone();
            TranslateToken(clone);
            __result = clone;
        }

        private static void AfterInsertions(ref JArray __result)
        {
            if (__result == null || _replacements == null || !IsKoreanLocale()) return;
            var clone = (JArray)__result.DeepClone();
            TranslateToken(clone);
            __result = clone;
        }

        private static void BeforeInsertionsApply()
        {
            _insertionsApplyDepth++;
        }

        private static Exception AfterInsertionsApply(Exception __exception)
        {
            if (_insertionsApplyDepth > 0) _insertionsApplyDepth--;
            return __exception;
        }

        private static void AfterModDialogueCreate(string __0, ref Dialogue __result)
        {
            if (_insertionsApplyDepth <= 0 || __result == null || __0 == null || _replacements == null || !IsKoreanLocale()) return;
            string ko;
            if (_replacements.TryGetValue(__0, out ko))
                __result.plainText = ko;
        }

        private static void TranslateToken(JToken token)
        {
            var obj = token as JObject;
            if (obj != null)
            {
                string zh = null;
                var zhToken = obj["zh"] as JValue;
                if (zhToken != null && zhToken.Type == JTokenType.String)
                    zh = zhToken.Value as string;

                string ko = null;
                if (zh != null) _replacements.TryGetValue(zh, out ko);

                if (ko != null)
                {
                    if (obj["en"] != null && obj["en"].Type == JTokenType.String)
                        obj["en"] = ko;
                }
                else
                {
                    var enToken = obj["en"] as JValue;
                    if (enToken != null && enToken.Type == JTokenType.String)
                    {
                        var en = enToken.Value as string;
                        if (en != null && _replacements.TryGetValue(en, out ko))
                            obj["en"] = ko;
                    }
                }

                foreach (var prop in obj.Properties())
                {
                    if (prop.Name == "en" || prop.Name == "zh") continue;
                    TranslateToken(prop.Value);
                }
                return;
            }
            var arr = token as JArray;
            if (arr != null)
            {
                for (int i = 0; i < arr.Count; i++)
                    TranslateToken(arr[i]);
            }
        }
    }
}
