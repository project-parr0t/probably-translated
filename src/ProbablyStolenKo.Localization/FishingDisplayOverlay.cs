using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ProbablyStolenKo
{
    internal sealed class FishingDisplayOverlay
    {
        internal const string TargetModId = "ps-fishing-gameplay";
        private const string Owner = "probably-stolen-ko-localization.fishing-display";
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static MethodInfo _powderSetter;
        private static FieldInfo _departureDots;
        private Harmony _harmony;

        internal void Apply(LoadedMod loaded)
        {
            if (_harmony != null) return;
            if (loaded == null || loaded.Assembly == null) throw new ArgumentNullException(nameof(loaded));
            if (loaded.Manifest == null || loaded.Manifest.ID != TargetModId) return;
            var assembly = loaded.Assembly;
            var reagent = assembly.GetType("TackleShop.ReagentSynthesisRuntime", true);
            var powder = assembly.GetType("TackleShop.FishPowderChemistryRuntime", true);
            var tidal = assembly.GetType("TackleShop.TidalExpeditionRuntime", true);
            var error = reagent.GetMethod("Error", Static, null, new[] { typeof(Exception) }, null);
            var draw = tidal.GetMethod("DrawDepartureLoading", Static, null, new[] { typeof(UnityEngine.Rect) }, null);
            // Validate the actual label consumer's text slot, even though projection occurs at its array read.
            var label = tidal.GetMethod("DrawReadableLabel", Static, null,
                new[] { typeof(UnityEngine.Rect), typeof(string), typeof(UnityEngine.GUIStyle), typeof(int) }, null);
            _powderSetter = powder.GetMethod("SetRemainingMilligrams", Static, null,
                new[] { typeof(GameItem), typeof(long), typeof(long) }, null);
            _departureDots = tidal.GetField("DepartureDots", Static);
            if (error == null || error.ReturnType != typeof(void) || draw == null || draw.ReturnType != typeof(void) ||
                label == null || label.ReturnType != typeof(void) || _powderSetter == null ||
                _departureDots == null || _departureDots.FieldType != typeof(string[]))
            {
                ClearReferences();
                throw new MissingMethodException("Fishing display consumer contract changed");
            }
            var harmony = new Harmony(Owner);
            try
            {
                harmony.Patch(error, transpiler: new HarmonyMethod(typeof(FishingDisplayOverlay), nameof(ProjectErrorRead)));
                harmony.Patch(draw, transpiler: new HarmonyMethod(typeof(FishingDisplayOverlay), nameof(ProjectDepartureRead)));
                _harmony = harmony;
            }
            catch
            {
                harmony.UnpatchAll(Owner);
                ClearReferences();
                throw;
            }
        }

        internal void Restore()
        {
            try { if (_harmony != null) _harmony.UnpatchAll(Owner); }
            finally { _harmony = null; ClearReferences(); }
        }

        private static void ClearReferences()
        {
            _powderSetter = null;
            _departureDots = null;
        }

        private static IEnumerable<CodeInstruction> ProjectErrorRead(IEnumerable<CodeInstruction> instructions)
        {
            var getter = typeof(Exception).GetProperty(nameof(Exception.Message)).GetGetMethod();
            var formatter = typeof(FishingDisplayOverlay).GetMethod(nameof(DisplayMessage), Static);
            int count = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(getter))
                {
                    // Same stack contract as get_Message; only this owned Error method is patched.
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = formatter;
                    count++;
                }
                yield return instruction;
            }
            if (count != 1) throw new InvalidOperationException("Fishing Error message edge changed");
        }

        private static IEnumerable<CodeInstruction> ProjectDepartureRead(IEnumerable<CodeInstruction> instructions)
        {
            var formatter = typeof(FishingDisplayOverlay).GetMethod(nameof(DisplayDeparture), Static);
            bool pending = false;
            int count = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldsfld && Equals(instruction.operand, _departureDots)) pending = true;
                yield return instruction;
                if (pending && instruction.opcode == OpCodes.Ldelem_Ref)
                {
                    yield return new CodeInstruction(OpCodes.Call, formatter);
                    pending = false;
                    count++;
                }
            }
            if (pending || count != 1) throw new InvalidOperationException("Fishing departure array read changed");
        }

        private static string DisplayDeparture(string raw)
        {
            if (LocHelper.GetCurrentLocaleCode() != "ko") return raw;
            switch (raw)
            {
                case "Loading.": return "불러오는 중.";
                case "Loading..": return "불러오는 중..";
                case "Loading...": return "불러오는 중...";
                default: return raw;
            }
        }

        private static string DisplayMessage(Exception exception)
        {
            var raw = exception.Message;
            var argument = exception as ArgumentException;
            if (LocHelper.GetCurrentLocaleCode() != "ko" || argument == null || _powderSetter == null ||
                !Equals(exception.TargetSite, _powderSetter)) return raw;
            string korean;
            switch (argument.ParamName)
            {
                case "item": korean = "품목"; break;
                case "milligrams": korean = "밀리그램"; break;
                case "batchValue": korean = "묶음 가치"; break;
                default: return raw;
            }
            // Preserve the OS/framework diagnostic verbatim except its bounded parameter value.
            var parameter = argument.ParamName;
            var marker = "Parameter name: " + parameter;
            int start = raw.IndexOf(marker, StringComparison.Ordinal);
            if (start >= 0 && (start == 0 || raw[start - 1] == '\n') &&
                (start + marker.Length == raw.Length || raw[start + marker.Length] == '\r' || raw[start + marker.Length] == '\n'))
                return raw.Substring(0, start + 16) + korean + raw.Substring(start + marker.Length);
            marker = "(Parameter '" + parameter + "')";
            start = raw.IndexOf(marker, StringComparison.Ordinal);
            if (start >= 0 && (start == 0 || char.IsWhiteSpace(raw[start - 1])) &&
                (start + marker.Length == raw.Length || raw[start + marker.Length] == '\r' || raw[start + marker.Length] == '\n'))
                return raw.Substring(0, start + 12) + korean + raw.Substring(start + 12 + parameter.Length);
            return raw;
        }
    }
}
