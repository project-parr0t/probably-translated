using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ProbablyStolenKo
{
    internal sealed class DisasterDialogueContextOverlay
    {
        internal const string TargetModId = "disaster_day";
        private const string EventsType = "DisasterDayEvents";
        private Harmony _harmony;

        internal void Apply()
        {
            if (_harmony != null) return;
            var harmony = new Harmony("probably-stolen-ko-localization.disaster-dialogue-context");
            try
            {
                Patch(harmony, "CreateCh4Captain1", Type.EmptyTypes, nameof(Chapter4First));
                Patch(harmony, "CreateCh4Captain2", Type.EmptyTypes, nameof(Chapter4Second));
                Patch(harmony, "CreateCh5Captain1", Type.EmptyTypes, nameof(Chapter5First));
                Patch(harmony, "CreateCh5Captain2", Type.EmptyTypes, nameof(Chapter5Second));
                Patch(harmony, "AfterCaptainBest", new[] { typeof(string) }, nameof(BestEnding));
                Patch(harmony, "AfterCaptain", new[] { typeof(string), typeof(int), typeof(bool) }, nameof(OtherEndings));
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

        private static void Patch(Harmony harmony, string factory, Type[] signature, string transpiler) =>
            harmony.Patch(ModReflect.Target(EventsType, factory, signature),
                transpiler: new HarmonyMethod(typeof(DisasterDialogueContextOverlay), transpiler));

        private static IEnumerable<CodeInstruction> Chapter4First(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) =>
            Rewrite(instructions, __originalMethod, 1, 4, 1);
        private static IEnumerable<CodeInstruction> Chapter4Second(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) =>
            Rewrite(instructions, __originalMethod, 1, 1, 6);
        private static IEnumerable<CodeInstruction> Chapter5First(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) =>
            Rewrite(instructions, __originalMethod, 1, 3, 1);
        private static IEnumerable<CodeInstruction> Chapter5Second(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) =>
            Rewrite(instructions, __originalMethod, 1, 1, 7);
        private static IEnumerable<CodeInstruction> BestEnding(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) =>
            Rewrite(instructions, __originalMethod, 1, 1, 3);
        private static IEnumerable<CodeInstruction> OtherEndings(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod) =>
            Rewrite(instructions, __originalMethod, 4, 4, 3);

        // Preserve the original lookup, list, graph and callbacks. Carry the key and the
        // actual factory-local client across each lookup; there is no ambient speaker state.
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,
            MethodBase factory, int expectedClients, int expectedLists, int expectedLookups)
        {
            var constructor = ModReflect.Target(EventsType, "NewCaptainClient",
                new[] { typeof(string), typeof(StoreClient.ClientIntent) });
            var lines = ModReflect.Target(EventsType, "Lines", new[] { typeof(string[]) });
            var translateList = new HarmonyMethod(typeof(DisasterDialogueContextOverlay), nameof(TranslateLines)).method;
            var translateLine = new HarmonyMethod(typeof(DisasterDialogueContextOverlay), nameof(TranslateLine)).method;
            CodeInstruction clientLoad = null;
            bool captureClient = false;
            int clients = 0, lists = 0, lookups = 0;
            foreach (var instruction in instructions)
            {
                if (captureClient)
                {
                    clientLoad = LoadStoredClient(instruction);
                    clients++;
                    captureClient = false;
                }
                if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, constructor))
                    captureClient = true;

                bool isList = instruction.opcode == OpCodes.Call && Equals(instruction.operand, lines);
                // Inspect the native call operand: another prerequisite can also have a global Loc type.
                bool isLookup = instruction.opcode == OpCodes.Call && instruction.operand is MethodInfo method &&
                    method.Name == "T" && method.ReturnType == typeof(string) && method.DeclaringType.FullName == "Loc" &&
                    method.DeclaringType.Assembly == factory.DeclaringType.Assembly;
                if (isList || isLookup)
                {
                    if (clientLoad == null)
                        throw new InvalidOperationException("Disaster dialogue lookup precedes its client.");
                    var duplicate = new CodeInstruction(OpCodes.Dup);
                    duplicate.MoveLabelsFrom(instruction);
                    duplicate.blocks.AddRange(instruction.blocks);
                    instruction.blocks.Clear();
                    yield return duplicate;
                    yield return instruction;
                    yield return new CodeInstruction(clientLoad.opcode, clientLoad.operand);
                    yield return new CodeInstruction(OpCodes.Call, isList ? translateList : translateLine);
                    if (isList) lists++; else lookups++;
                }
                else yield return instruction;
            }
            if (captureClient || clients != expectedClients || lists != expectedLists || lookups != expectedLookups)
                throw new InvalidOperationException("Disaster captain dialogue factory layout changed.");
        }

        private static CodeInstruction LoadStoredClient(CodeInstruction store)
        {
            if (store.opcode == OpCodes.Stloc_0) return new CodeInstruction(OpCodes.Ldloc_0);
            if (store.opcode == OpCodes.Stloc_1) return new CodeInstruction(OpCodes.Ldloc_1);
            if (store.opcode == OpCodes.Stloc_2) return new CodeInstruction(OpCodes.Ldloc_2);
            if (store.opcode == OpCodes.Stloc_3) return new CodeInstruction(OpCodes.Ldloc_3);
            if (store.opcode == OpCodes.Stloc_S) return new CodeInstruction(OpCodes.Ldloc_S, store.operand);
            if (store.opcode == OpCodes.Stloc) return new CodeInstruction(OpCodes.Ldloc, store.operand);
            throw new InvalidOperationException("Disaster captain factory no longer stores its client immediately.");
        }

        private static List<string> TranslateLines(string[] keys, List<string> translated, StoreClient client)
        {
            if (!TryGetRole(client, out var replacement)) return translated;
            for (int i = 0; i < keys.Length; i++)
                translated[i] = ForRole(keys[i], translated[i], replacement);
            return translated;
        }

        private static string TranslateLine(string key, string translated, StoreClient client) =>
            TryGetRole(client, out var replacement) ? ForRole(key, translated, replacement) : translated;

        private static bool TryGetRole(StoreClient client, out bool replacement)
        {
            replacement = false;
            if (client == null || LocHelper.GetCurrentLocaleCode() != "ko") return false;
            // NewCaptainClient uses CaptainSprite: injured_soldier_result == 3 selects
            // the replacement. The paired-soldier ending has its own speaker-specific keys.
            if (client.spriteName == "npc_upper_soldier_b")
            {
                replacement = true;
                return true;
            }
            return client.spriteName == "npc_upper_soldier";
        }

        private static string ForRole(string key, string original, bool replacement)
        {
            if (!replacement)
            {
                if (key == "ch4_captain1_end") return "탄약 좀 팔아 주게. 쓸 일이 없길 바라네.";
                if (key == "ch5_end_lh_soldier_1") return "늘 사던 걸로.";
                return original;
            }
            switch (key)
            {
                case "ch4_captain1_3": return "이제 동부 단지 주변 봉쇄선을 지휘하고 있어요.";
                case "ch4_captain1_4": return "부하들이 지쳐 가고 있어요. 밤마다 건물에서 소리가 들려요. 문 두드리는 소리, 외치는 소리, 우는 소리요.";
                case "ch4_captain1_5": return "누군가 문 너머로 애원했어요. 안에 아프지 않은 아이들이 있다고 하더군요.";
                case "ch4_captain1_6": return "전 명령을 따를 뿐이에요.";
                case "ch4_captain1_end": return "탄약을 좀 팔아 주세요. 쓸 일이 없길 바라요.";
                case "ch4_captain2_1": return "또 뵙네요.";
                case "ch4_captain2_2": return "밖에서는 그날 일이 “병사가 가게에서 환자를 죽였다”로 알려졌더군요.";
                case "ch4_captain2_3": return "해명할 생각은 없어요. 사장님도 직접 보셨잖아요. 그자는 더는 환자가 아니었어요.";
                case "ch4_captain2_4": return "우리가 쏘지 않았다면 바닥에 쓰러진 건 사장님이었을 거예요.";
                case "ch4_captain2_5": return "…한 가지 더 있어요. 원래 사장님께 말해선 안 되는 건데요.";
                case "ch4_captain2_6": return "상부의 명령이에요. 며칠 뒤 격리 구역의 경비를 철수시키고 출입구를 봉쇄한대요.";
                case "ch4_captain2_7": return "안에는 아직 사람들이 있어요. 라이트하우스는 그들이 “더는 손쓸 수 없는 상태”라고 하더군요.";
                case "ch4_captain2_end": return "부하들에게 줄 음식 좀 주세요.";
                case "ch4_captain2_refuse_1": return "…말은 쉽죠.";
                case "ch4_captain2_refuse_2": return "그래도 고마워요. 적어도 누군가는 그렇게 말해 줬으니까요.";
                case "ch4_captain2_silent_1": return "…아무 말도 하지 않은 걸로 해 주세요.";
                case "ch5_captain1_2": return "결정이 났어요. 격리 구역은 폐쇄돼요. 그 전에 우리 부대가 연구 기록과 샘플, 약품을 반출해요.";
                case "ch5_captain1_3": return "그다음엔... 부대가 들어가 감염자를 전부 “처리”해요. 어느 단계든 상관없이요.";
                case "ch5_captain1_end": return "탄약 좀 주세요.";
                case "ch5_captain2_1": return "모레 밤에 출동해요.";
                case "ch5_captain2_2": return "...하층이 뒤숭숭해요. 여기엔 사람들이 드나드니, 뭔가 들으신 거 없나요?";
                case "ch5_captain2_end": return "평소대로 탄약을 주세요.";
                case "ch5_captain2_tell_1": return "...확실한가요?";
                case "ch5_captain2_tell_2": return "...알겠어요. 보고할게요.";
                case "ch5_captain2_tell_3": return "고마워요.";
                case "ch5_captain2_quiet_1": return "그런가요. 다행이네요.";
                case "ch5_end_lhs_soldier_1": return "사장님.";
                case "ch5_end_lhs_soldier_2": return "그날 밤 명령은 생포였어요. 오랫동안 부하들을 지휘했지만 그런 명령은 처음 들어 봤죠.";
                case "ch5_end_lhs_soldier_3": return "…나쁘지 않네요.";
                case "ch5_end_both_soldier_1": return "탄약 좀 주세요.";
                case "ch5_end_both_soldier_2": return "그날 밤 양쪽에서 많은 사람이 죽었어요. 명령은 수행됐고요.";
                case "ch5_end_both_soldier_3": return "…그 연구원도 안에 있었어요. 부상자들을 안으로 끌어들이려고 뛰쳐나왔죠.";
                case "ch5_end_lh_soldier_1": return "늘 사던 걸로 주세요.";
                case "ch5_end_lh_soldier_3": return "요즘 하층은 조용해요.";
                case "ch5_end_soldier_buy": return "늘 사던 탄약으로 주세요.";
                default: return original;
            }
        }
    }
}
