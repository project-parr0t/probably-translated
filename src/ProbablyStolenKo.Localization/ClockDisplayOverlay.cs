using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ProbablyStolenKo
{
    // RealTimeClock 1.6.0: localize only the four display composition producers.
    // Keep their numeric formatting, clock reads, rounding and alarm mutations native.
    internal sealed class ClockDisplayOverlay
    {
        internal const string TargetModId = "user.realtimeclock";
        private const string Owner = "probably-stolen-ko-localization.clock-display";
        private Harmony _harmony;

        internal void Apply(LoadedMod loaded)
        {
            if (_harmony != null) return;
            if (loaded == null || loaded.Assembly == null) throw new ArgumentNullException(nameof(loaded));
            if (loaded.Manifest == null || loaded.Manifest.ID != TargetModId) return;
            Type settings = null, window = null, view = null;
            // The producers are private. Use the game's prerequisite-scoped metadata API,
            // never Assembly.GetTypes/GetMethod or an invocation into foreign internals.
            foreach (var type in ModReflect.Types(TargetModId))
            {
                if (type.Assembly != loaded.Assembly) continue;
                switch (type.FullName)
                {
                    case "ClockSettings": settings = type; break;
                    case "AlarmWindow": window = type; break;
                    case "AlarmArt+View": view = type; break;
                }
            }
            if (settings == null || window == null || view == null)
                throw new MissingMemberException("Clock display producer types changed.");
            var harmony = new Harmony(Owner);
            try
            {
                Patch(harmony, settings, "Title", new[] { typeof(int) }, typeof(string), nameof(Title));
                Patch(harmony, window, "Duration", new[] { typeof(double) }, typeof(string), nameof(Duration));
                Patch(harmony, window, "TimeText", new[] { typeof(DateTime), typeof(bool) }, typeof(string), nameof(TimeText));
                Patch(harmony, window, "Fill", new[] { view }, typeof(void), nameof(Fill));
                _harmony = harmony;
            }
            catch
            {
                harmony.UnpatchAll(Owner);
                throw;
            }
        }

        internal void Restore()
        {
            if (_harmony == null) return;
            _harmony.UnpatchAll(Owner);
            _harmony = null;
        }

        private static void Patch(Harmony harmony, Type type, string name, Type[] parameters,
            Type result, string transpiler)
        {
            var method = (MethodInfo)ModReflect.Target(type, name, parameters);
            if (!method.IsStatic || method.ReturnType != result)
                throw new MissingMethodException("Clock display producer signature changed: " + name);
            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(ClockDisplayOverlay), transpiler));
        }

        private static IEnumerable<CodeInstruction> Title(IEnumerable<CodeInstruction> instructions) =>
            Fragments(instructions,
                new[] { "（裝了 ", " 個時鐘）", "（装了 ", " 个时钟）", " (", " clocks)", " clock)" },
                new[] { " (시계 ", "개)", " (시계 ", "개)", " (시계 ", "개)", "개)" });

        private static IEnumerable<CodeInstruction> Duration(IEnumerable<CodeInstruction> instructions) =>
            Fragments(instructions,
                new[] { " 秒", " 秒", " s", " 分鐘", " 分钟", " min", " 小時", " 小时", " h",
                    " 小時 ", " 分", " 小时 ", " 分", " h ", " min" },
                new[] { " 초", " 초", " 초", "분", "분", "분", "시간", "시간", "시간",
                    "시간 ", "분", "시간 ", "분", "시간 ", "분" });

        private static IEnumerable<CodeInstruction> Fill(IEnumerable<CodeInstruction> instructions) =>
            Fragments(instructions,
                new[] { "還有 ", "还有 ", "In ", " 響", " 响", "Rings at " },
                new[] { "남은 시간: ", "남은 시간: ", "남은 시간: ", "에 울림", "에 울림", "울리는 시각: " });

        private static IEnumerable<CodeInstruction> TimeText(IEnumerable<CodeInstruction> instructions)
        {
            var join = new HarmonyMethod(typeof(ClockDisplayOverlay), nameof(JoinTimeSuffix)).method;
            bool pending = false;
            int joins = 0;
            foreach (var instruction in Fragments(instructions,
                new[] { "上午 ", "下午 ", "上午 ", "下午 " },
                new[] { "오전 ", "오후 ", "오전 ", "오후 " }))
            {
                if (instruction.opcode == OpCodes.Ldstr && Equals(instruction.operand, " PM"))
                    pending = true;
                else if (pending && instruction.opcode != OpCodes.Nop)
                {
                    // This exact join follows the English AM/PM branch. Preserve the
                    // already-formatted time, but put Korean 오전/오후 before it.
                    if (instruction.opcode != OpCodes.Call || !(instruction.operand is MethodInfo method) ||
                        method.DeclaringType != typeof(string) || method.Name != "Concat")
                        throw new InvalidOperationException("Clock time suffix join changed.");
                    instruction.operand = join;
                    pending = false;
                    joins++;
                }
                yield return instruction;
            }
            if (pending || joins != 1)
                throw new InvalidOperationException("Clock time suffix branch changed.");
        }

        // Ordered literal contracts cover all three original language branches. Replacing
        // a value at its producer cannot touch save keys, unrelated prose or another mod.
        private static IEnumerable<CodeInstruction> Fragments(IEnumerable<CodeInstruction> instructions,
            string[] originals, string[] korean)
        {
            var select = new HarmonyMethod(typeof(ClockDisplayOverlay), nameof(SelectFragment)).method;
            int next = 0;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Ldstr || !(instruction.operand is string literal)) continue;
                bool selected = false;
                for (int i = 0; i < originals.Length; i++)
                {
                    if (literal == originals[i]) { selected = true; break; }
                }
                if (!selected) continue;
                if (next == originals.Length || literal != originals[next])
                    throw new InvalidOperationException("Clock display literal order changed.");
                yield return new CodeInstruction(OpCodes.Ldstr, korean[next++]);
                yield return new CodeInstruction(OpCodes.Call, select);
            }
            if (next != originals.Length)
                throw new InvalidOperationException("Clock display literal count changed.");
        }

        private static string SelectFragment(string original, string korean) =>
            LocHelper.GetCurrentLocaleCode() == "ko" ? korean : original;

        private static string JoinTimeSuffix(string time, string suffix)
        {
            if (LocHelper.GetCurrentLocaleCode() != "ko") return string.Concat(time, suffix);
            // Only the pinned AM/PM join calls this method, with these two source literals.
            return string.Concat(suffix == " AM" ? "오전 " : "오후 ", time);
        }
    }
}
