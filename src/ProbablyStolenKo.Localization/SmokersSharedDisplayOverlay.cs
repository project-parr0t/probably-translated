using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace ProbablyStolenKo
{
    // Shared non-dialogue consumers of the pinned Smokers 0.5.15 dialogue exclusions.
    // Never localize the raw lighter tag, Intel dictionary keys, or item/event identifiers.
    internal sealed partial class SmokersDisplayOverlay
    {
        private readonly Tracker<StoreEvent> _sharedEvents = new Tracker<StoreEvent>();
        private readonly Tracker<NegociationData> _sharedReasons = new Tracker<NegociationData>();

        // Called inside the existing Apply try block, using its already resolved source types and Harmony owner.
        private void ApplySharedDisplay(Harmony harmony, Type events, Type types)
        {
            foreach (var method in new[] { "StrictTobaccoControl", "TobaccoBadHarvest", "SmuggledTobaccoFlood" })
                harmony.Patch(ModReflect.Target(events, method, Type.EmptyTypes),
                    postfix: new HarmonyMethod(typeof(SmokersDisplayOverlay), nameof(SharedEventBuilt)));
            harmony.Patch(ModReflect.Target(typeof(GameItem), nameof(GameItem.GetDisplayName), new[] { typeof(bool) }),
                transpiler: new HarmonyMethod(typeof(SmokersDisplayOverlay), nameof(TranspileLighterDisplayName)));
            // Attach to the native mod's postfix, not a competing game-level type-name postfix.
            harmony.Patch(ModReflect.Target(types, "Postfix", new[] { typeof(string), typeof(string).MakeByRefType() }),
                postfix: new HarmonyMethod(typeof(SmokersDisplayOverlay), nameof(SharedLighterType)));
        }

        private static void SharedEventBuilt(StoreEvent __result)
        {
            var active = _active;
            if (active == null || __result == null) return;
            var native = __result.displayName;
            var key = SharedEventKey(__result.identifier, native);
            if (key == null) return;
            if (!active._sharedEvents.Contains(__result)) active._sharedEvents.Set(__result, native, key);
            var korean = Korean;
            var translated = Translate(key);
            if (korean) __result.displayName = translated;
            if (__result.negociationDatas == null) return;
            foreach (var reason in __result.negociationDatas)
            {
                // The native factories copy displayName into reason. Do not alter the headline, tag, value or GUID.
                if (reason == null || reason.reason != native) continue;
                if (!active._sharedReasons.Contains(reason)) active._sharedReasons.Set(reason, reason.reason, key);
                if (korean) reason.reason = translated;
            }
        }

        private static string SharedEventKey(string id, string native)
        {
            string key, russian;
            switch (id)
            {
                case "ps_strict_tobacco_control": key = "严格控烟"; russian = "Строгий контроль табака"; break;
                case "ps_tobacco_bad_harvest": key = "烟草歉收"; russian = "Неурожай табака"; break;
                case "ps_smuggled_tobacco_flood": key = "私烟泛滥"; russian = "Наплыв контрабандных сигарет"; break;
                default: return null;
            }
            // Korean comes exclusively from the existing reviewed table. These exact Russian aliases are
            // native Loc.RuDict outputs absent from that table, not replacement translations or identity rewrites.
            return native == russian || Translate(native) == Translate(key) ? key : null;
        }

        private static IEnumerable<CodeInstruction> TranspileLighterDisplayName(IEnumerable<CodeInstruction> instructions)
        {
            var getter = ModReflect.Target(typeof(GameItem), "get_name", Type.EmptyTypes);
            var projection = AccessTools.DeclaredMethod(typeof(SmokersDisplayOverlay), nameof(LighterDisplayName));
            var reads = 0;
            foreach (var instruction in instructions)
            {
                if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) && Equals(instruction.operand, getter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = projection;
                    reads++;
                }
                yield return instruction;
            }
            if (reads != 3) throw new InvalidOperationException("Smokers display-name read shape changed.");
        }

        private static string LighterDisplayName(GameItem item)
        {
            // Project the native name branch, not the tiny getter which callers may have inlined.
            // GetDisplayName's player-assigned custom-name branch and fallback IDs stay untouched.
            var raw = item.name;
            if (!Korean || item.identifier != "ps_lighter") return raw;
            var translated = Translate("打火机");
            return raw == "Зажигалка" || Translate(raw) == translated ? translated : raw;
        }

        private static void SharedLighterType(string __0, ref string __1)
        {
            if (Korean && __0 == "打火机") __1 = Translate("打火机");
        }

        private void RefreshSharedDisplay(bool korean)
        {
            _sharedEvents.Refresh(RefreshSharedEvent, korean);
            _sharedReasons.Refresh(RefreshSharedReason, korean);
        }

        private static void RefreshSharedEvent(StoreEvent source, Pair snapshot, bool korean)
        {
            var translated = Translate(snapshot.B);
            if (source.displayName == snapshot.A || source.displayName == translated)
                source.displayName = korean ? translated : snapshot.A;
        }

        private static void RefreshSharedReason(NegociationData source, Pair snapshot, bool korean)
        {
            var translated = Translate(snapshot.B);
            if (source.reason == snapshot.A || source.reason == translated)
                source.reason = korean ? translated : snapshot.A;
        }

        // Called after the existing Restore has performed RefreshDisplays(false), which also refreshes this slice.
        private void ClearSharedDisplay()
        {
            _sharedEvents.Clear();
            _sharedReasons.Clear();
        }
    }
}
