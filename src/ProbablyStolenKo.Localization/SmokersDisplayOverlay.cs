using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ProbablyStolenKo
{
    // Source: ProbablySmokers 0.6.13, 106ce86a06bda24375590973cd7f22593f4719aa5ba732f7d5f89cd1c63c561c.
    // Install only with the companion Loc.T exclusion list. Raw dialogue is retained until its typed display sink.
    internal sealed partial class SmokersDisplayOverlay
    {
        private const string TargetId = "ProbablySmokers";
        private const string HarmonyId = "probably-stolen-ko-localization.smokers-display";
        private static SmokersDisplayOverlay _active;
        private static readonly object ClientMarker = new object();
        private static readonly MethodInfo ClientNameProjection = AccessTools.DeclaredMethod(typeof(SmokersDisplayOverlay), nameof(ClientDisplayName));
        private Harmony _harmony;
        private string _locale;
        private readonly Tracker<Dialogue> _dialogues = new Tracker<Dialogue>();
        private readonly ConditionalWeakTable<StoreClient, object> _clients = new ConditionalWeakTable<StoreClient, object>();
        private readonly Tracker<GameItem> _choices = new Tracker<GameItem>();
        private readonly Dictionary<MethodBase, int[]> _sinkCounts = new Dictionary<MethodBase, int[]>();
        private readonly Dictionary<MethodBase, int> _clientNameReads = new Dictionary<MethodBase, int>();
        private readonly List<TextState> _texts = new List<TextState>();
        private readonly List<BookState> _books = new List<BookState>();
        private MethodBase _setText, _addChoice;
        private string _tobaccoPlantOriginal;
        private bool _restoring;

        private static bool Korean => _active != null && !_active._restoring && LocHelper.GetCurrentLocaleCode() == "ko";

        internal void Apply(LoadedMod loaded)
        {
            if (_harmony != null || loaded?.Manifest?.ID != TargetId || loaded.Assembly == null) return;
            var types = new Dictionary<string, Type>(StringComparer.Ordinal);
            foreach (var type in ModReflect.Types(TargetId))
                if (type.Assembly == loaded.Assembly && type.FullName != null) types.Add(type.FullName, type);
            Type T(string name) => types["ProbablySmokers." + name];
            var harmony = new Harmony(HarmonyId);
            _active = this;
            try
            {
                _setText = ModReflect.Target(typeof(Dialogue), nameof(Dialogue.SetText), new[] { typeof(string), typeof(string) });
                _addChoice = ModReflect.Target(typeof(Dialogue), nameof(Dialogue.AddChoice), new[] { typeof(GameItem), typeof(string), typeof(string), typeof(Dialogue), typeof(Action), typeof(Func<bool>) });
                void S(string type, string name, Type[] signature, int texts, int choices)
                {
                    var target = ModReflect.Target(T(type), name, signature);
                    _sinkCounts.Add(target, new[] { texts, choices });
                    harmony.Patch(target, transpiler: new HarmonyMethod(typeof(SmokersDisplayOverlay), nameof(TranspileSinks)));
                }
                S("Dlg", "Build", new[] { typeof(string), typeof(string[]), typeof(Action), typeof(Action) }, 2, 0);
                S("Dlg", "Single", new[] { typeof(string), typeof(string), typeof(Action) }, 1, 0);
                S("IntelDialog", "BuildDialog", new[] { typeof(StoreClient), typeof(string), typeof(Func<StoreEvent>), typeof(int), typeof(int) }, 5, 0);
                S("NativePhone", "BuildDialog", new[] { typeof(StorePhoneClient) }, 4, 2);
                S("NativePhone", "Order", new[] { typeof(StorePhoneClient), typeof(int), typeof(Dialogue), typeof(string) }, 2, 0);
                S("NativePhone+<>c__DisplayClass9_0", "<BuildDialog>b__0", Type.EmptyTypes, 1, 0);
                S("Officials", "ChoiceChain", new[] { typeof(string), typeof(string[]), typeof(Action) }, 3, 0);
                S("Officials", "BuildCollectorBuyback", new[] { typeof(int) }, 0, 2);
                S("VerifierUI", "TriggerConfrontation", new[] { typeof(GameItem) }, 6, 1);
                void P(Type type, string name, Type[] signature, string postfix) => harmony.Patch(ModReflect.Target(type, name, signature), postfix: new HarmonyMethod(typeof(SmokersDisplayOverlay), postfix));
                harmony.Patch(ModReflect.Target(T("Popup"), "Show", new[] { typeof(string) }), prefix: new HarmonyMethod(typeof(SmokersDisplayOverlay), nameof(PopupText)));
                harmony.Patch(ModReflect.Target(T("Popup"), "ShowChoices", new[] { typeof(string), typeof(string[]), typeof(Action[]) }), prefix: new HarmonyMethod(typeof(SmokersDisplayOverlay), nameof(PopupChoices)));
                P(T("Clients"), "Build", new[] { T("Core.ClientDefinition"), typeof(int) }, nameof(ClientBuilt));
                P(T("Vendors"), "Build", new[] { T("Core.VendorDefinition"), typeof(int) }, nameof(ClientBuilt));
                P(T("Officials"), "MakeClient", new[] { typeof(string), typeof(string), typeof(string), typeof(string), typeof(string[]), typeof(int), typeof(Action), typeof(Action) }, nameof(ClientBuilt));
                P(T("Officials"), "MakeCollectorClient", new[] { typeof(int), typeof(string[]), typeof(Action), typeof(Action) }, nameof(ClientBuilt));
                // Keep canonical customer/phone names intact: the mod also uses them as lookup keys.
                P(T("Patch_ClientDisplayName"), "Postfix", new[] { typeof(string), typeof(string).MakeByRefType() }, nameof(ClientNameCached));
                P(T("Patch_TobaccoControlPhoneName"), "Postfix", new[] { typeof(StorePhoneClient), typeof(string).MakeByRefType() }, nameof(PhoneNameDisplay));
                void N(Type type, string name, Type argument, int reads)
                {
                    var target = ModReflect.Target(type, name, new[] { argument });
                    _clientNameReads.Add(target, reads);
                    harmony.Patch(target, transpiler: new HarmonyMethod(typeof(SmokersDisplayOverlay), nameof(TranspileClientNames)));
                }
                N(typeof(DialogUIManager), nameof(DialogUIManager.DisplayClientText), typeof(Dialogue), 2);
                N(typeof(DialogUIManager), nameof(DialogUIManager.DisplaySecText), typeof(Dialogue), 1);
                N(typeof(DialogUIManager), nameof(DialogUIManager.PlayClientSingleText), typeof(string), 1);
                N(typeof(DialoguePhoneUIManager), nameof(DialoguePhoneUIManager.PlayClientSingleText), typeof(string), 1);
                N(typeof(NegociationUIManager), "RefreshClientHeader", typeof(StoreClient), 1);
                // Patch the source mod's postfix result itself: no ordering race against its fallback table.
                P(T("Patch_TypeDisplayName"), "Postfix", new[] { typeof(string), typeof(string).MakeByRefType() }, nameof(TypeDisplay));
                ApplySharedDisplay(harmony, T("PSEvents"), T("Patch_TypeDisplayName"));
                P(T("VerifierUI"), "CreateText", new[] { typeof(RectTransform), typeof(TextMeshProUGUI), typeof(string), typeof(string), typeof(float), typeof(Color), typeof(TextAlignmentOptions), typeof(Vector2), typeof(Vector2), typeof(bool), typeof(TMP_FontAsset), typeof(Material) }, nameof(TextCreated));
                harmony.Patch(ModReflect.Target(T("VerifierUI"), "WrapText", new[] { typeof(string), typeof(int) }), prefix: new HarmonyMethod(typeof(SmokersDisplayOverlay), nameof(WrapText)));
                P(typeof(PaperUI), nameof(PaperUI.FromData), new[] { typeof(string), typeof(PaperBookData), typeof(string) }, nameof(BookCreated));
                P(typeof(GameItem), "get_name", Type.EmptyTypes, nameof(BookItemName));
                P(typeof(GameItem), "get_shortDescription", Type.EmptyTypes, nameof(BookItemDescription));
                ApplyTobaccoPlantDisplay(Korean);
                _harmony = harmony;
                _locale = LocHelper.GetCurrentLocaleCode();
            }
            catch
            {
                harmony.UnpatchAll(HarmonyId);
                Restore();
                throw;
            }
        }

        private static IEnumerable<CodeInstruction> TranspileSinks(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var expected = _active._sinkCounts[__originalMethod];
            var texts = 0; var choices = 0;
            foreach (var instruction in instructions)
            {
                if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) && Equals(instruction.operand, _active._setText))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = CodeInstruction.Call(typeof(SmokersDisplayOverlay), nameof(SetDialogue)).operand;
                    texts++;
                }
                else if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) && Equals(instruction.operand, _active._addChoice))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = CodeInstruction.Call(typeof(SmokersDisplayOverlay), nameof(AddChoice)).operand;
                    choices++;
                }
                yield return instruction;
            }
            if (texts != expected[0] || choices != expected[1]) throw new InvalidOperationException("Smokers display call shape changed: " + __originalMethod);
        }

        private static IEnumerable<CodeInstruction> TranspileClientNames(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var reads = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldfld && instruction.operand is FieldInfo field &&
                    field.DeclaringType == typeof(StoreClient) && field.Name == nameof(StoreClient.displayName))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = ClientNameProjection;
                    reads++;
                }
                yield return instruction;
            }
            if (reads != _active._clientNameReads[__originalMethod]) throw new InvalidOperationException("Smokers client-name display shape changed: " + __originalMethod);
        }

        private static string ClientDisplayName(StoreClient client)
        {
            var raw = client.displayName;
            return Korean && _active._clients.TryGetValue(client, out _) ? Translate(raw) : raw;
        }

        private static Dialogue SetDialogue(Dialogue dialogue, string title, string text)
        {
            _active._dialogues.Set(dialogue, title, text);
            return dialogue.SetText(Korean ? Translate(title) : title, Korean ? Translate(text) : text);
        }
        private static Dialogue AddChoice(Dialogue dialogue, GameItem item, string name, string description, Dialogue next, Action action, Func<bool> enabled)
        {
            if (item != null) _active._choices.Set(item, name, description);
            return dialogue.AddChoice(item, Korean ? Translate(name) : name, Korean ? Translate(description) : description, next, action, enabled);
        }
        private static void ClientBuilt(StoreClient __result)
        {
            if (__result != null && !_active._clients.TryGetValue(__result, out _)) _active._clients.Add(__result, ClientMarker);
        }
        private static void ClientNameCached(string __0, ref string __1)
        {
            // These are the two exact registry IDs installed by Patch_ShowcasePrediction.EnsureClients.
            if (Korean && (__0 == "ps_smoker" || __0 == "ps_smoke_vendor")) __1 = Translate(__1);
        }
        private static void PhoneNameDisplay(StorePhoneClient __0, ref string __1)
        {
            if (Korean && __0 != null && __0.locID == "ps_tobacco_control" && __0.dialogFuncId == "TobaccoControl") __1 = Translate(__1);
        }
        private static void TypeDisplay(string __0, ref string __1)
        {
            if (Korean && TypeNames.TryGetValue(__0, out var translated)) __1 = translated;
        }
        private static bool WrapText(string __0, ref string __result)
        {
            if (!Korean) return true;
            __result = __0; // TMP performs word wrapping; do not insert a newline every 22 UTF-16 code units.
            return false;
        }
        private static void TextCreated(TextMeshProUGUI __result)
        {
            if (__result == null) return;
            var state = new TextState(__result);
            _active._texts.Add(state);
            state.Apply(Korean);
        }
        private static void PopupText(ref string __0)
        {
            if (Korean) __0 = Translate(__0);
        }
        private static void PopupChoices(ref string __0, ref string[] __1)
        {
            if (!Korean) return;
            __0 = Translate(__0);
            if (__1 == null) return;
            string[] translated = null;
            for (var i = 0; i < __1.Length; i++)
            {
                var value = Translate(__1[i]);
                if (value == __1[i]) continue;
                if (translated == null) translated = (string[])__1.Clone();
                translated[i] = value;
            }
            if (translated != null) __1 = translated;
        }
        private static void BookCreated(PaperUI __result, string __2)
        {
            if (__result == null || __2 != TargetId || !BookJson.ContainsKey(__result.Data.id)) return;
            var state = new BookState(__result);
            _active._books.Add(state);
            state.Apply(Korean);
        }
        private static void BookItemName(GameItem __instance, ref string __result)
        {
            if (!Korean) return;
            if (__instance.identifierName == "ps_bureau_card") __result = "담배관리국 명함";
            else if (__instance.identifierName == "ps_lucky_card") __result = "담배 추첨 카드";
            else if (__instance.identifierName == "ps_voss_letter") __result = "보스의 자필 편지";
            else if (__instance.identifierName == "ps_voss_note_a4") __result = "보스의 쪽지";
            else if (__instance.identifierName == "ps_tobacco_guide") __result = "담배상이 되는 법";
            else if (__instance.identifierName == "ps_tobacco_notes") __result = "담배 재배 노트";
        }
        private static void BookItemDescription(GameItem __instance, ref string __result)
        {
            if (!Korean) return;
            if (__instance.identifierName == "ps_lucky_card")
                __result = "행운의 담배 자판기에서 추첨에 쓰거나, 휴대용 행운의 담배 자판기의 일회용 열쇠로 쓸 수 있는 카드입니다.";
            else if (__instance.identifierName == "ps_voss_letter")
                __result = "은은한 향이 나는 손편지예요.";
            else if (__instance.identifierName == "ps_voss_note_a4")
                __result = "카운터에 놓인 쪽지예요. 보스의 서명이 있어요.";
            else if (__instance.identifierName == "ps_tobacco_guide")
                __result = "낱개 담배부터 담배 허가증까지 다루는 입문서입니다.";
            else if (__instance.identifierName == "ps_tobacco_notes")
                __result = "담배 농부가 담배를 키우고 마는 요령을 적어 둔 노트입니다.";
        }

        internal void Refresh(string locale)
        {
            if (_harmony == null || _locale == locale) return;
            _locale = locale;
            RefreshDisplays(locale == "ko");
        }
        private void RefreshDisplays(bool ko)
        {
            ApplyTobaccoPlantDisplay(ko);
            _dialogues.Refresh(RefreshDialogue, ko);
            _choices.Refresh(RefreshChoice, ko);
            RefreshSharedDisplay(ko);
            for (var i = _texts.Count - 1; i >= 0; i--) if (!_texts[i].Apply(ko)) _texts.RemoveAt(i);
            for (var i = _books.Count - 1; i >= 0; i--) if (!_books[i].Apply(ko)) _books.RemoveAt(i);
        }
        private void ApplyTobaccoPlantDisplay(bool ko)
        {
            if (!PlantRegistry.Contains("ps_tobacco_seed")) return;
            var plant = PlantRegistry.Get("ps_tobacco_seed");
            if (plant == null) return;
            if (_tobaccoPlantOriginal == null) _tobaccoPlantOriginal = plant.displayName;
            if (plant.displayName == _tobaccoPlantOriginal || plant.displayName == "담배")
                plant.displayName = ko ? "담배" : _tobaccoPlantOriginal;
        }
        internal void Restore()
        {
            _restoring = true;
            RefreshDisplays(false);
            _tobaccoPlantOriginal = null;
            _harmony?.UnpatchAll(HarmonyId);
            _harmony = null;
            _sinkCounts.Clear();
            _clientNameReads.Clear();
            ClearSharedDisplay();
            _dialogues.Clear(); _clients.Clear(); _choices.Clear();
            _texts.Clear(); _books.Clear();
            if (ReferenceEquals(_active, this)) _active = null;
            _restoring = false;
            _locale = null;
        }

        private static void RefreshDialogue(Dialogue d, Pair p, bool ko)
        {
            if (Owns(d.title, p.A) && Owns(d.plainText, p.B)) d.SetText(ko ? Translate(p.A) : p.A, ko ? Translate(p.B) : p.B);
        }
        private static void RefreshChoice(GameItem c, Pair p, bool ko)
        {
            if (Owns(c.name, p.A)) c.name = ko ? Translate(p.A) : p.A;
            if (Owns(c.shortDescription, p.B)) c.shortDescription = ko ? Translate(p.B) : p.B;
        }
        private static bool Owns(string value, string raw) => value == raw || value == Translate(raw);
        private sealed class Pair { internal string A, B; }
        private sealed class Tracker<T> where T : class
        {
            private readonly ConditionalWeakTable<T, Pair> _table = new ConditionalWeakTable<T, Pair>();
            private readonly List<WeakReference<T>> _live = new List<WeakReference<T>>();
            internal bool Contains(T target) => _table.TryGetValue(target, out _);
            internal void Set(T target, string a, string b)
            {
                if (!_table.TryGetValue(target, out var pair))
                {
                    pair = new Pair(); _table.Add(target, pair); _live.Add(new WeakReference<T>(target));
                    if ((_live.Count & 63) == 0) for (var i = _live.Count - 1; i >= 0; i--) if (!_live[i].TryGetTarget(out _)) _live.RemoveAt(i);
                }
                pair.A = a; pair.B = b;
            }
            internal void Refresh(Action<T, Pair, bool> apply, bool ko)
            {
                for (var i = _live.Count - 1; i >= 0; i--)
                    if (_live[i].TryGetTarget(out var target) && _table.TryGetValue(target, out var pair)) apply(target, pair, ko);
                    else _live.RemoveAt(i);
            }
            internal void Clear() { _table.Clear(); _live.Clear(); }
        }
        private sealed class TextState
        {
            private readonly WeakReference<TextMeshProUGUI> _target;
            private readonly bool _autosize, _wrap;
            private readonly float _min, _max, _size;
            private readonly TMP_FontAsset _font;
            private readonly Material _material;
            private readonly TextOverflowModes _overflow;
            internal TextState(TextMeshProUGUI text)
            {
                _target = new WeakReference<TextMeshProUGUI>(text); _autosize = text.enableAutoSizing; _wrap = text.enableWordWrapping;
                _min = text.fontSizeMin; _max = text.fontSizeMax; _size = text.fontSize; _font = text.font; _material = text.fontSharedMaterial; _overflow = text.overflowMode;
            }
            internal bool Apply(bool ko)
            {
                if (!_target.TryGetTarget(out var text) || text == null) return false;
                text.enableAutoSizing = ko || _autosize;
                text.fontSizeMin = ko ? Math.Min(_size, 12f) : _min;
                text.fontSizeMax = ko ? _size : _max;
                text.enableWordWrapping = ko || _wrap;
                text.overflowMode = ko ? TextOverflowModes.Overflow : _overflow;
                if (ko && FontLoader.Instance != null && FontLoader.Instance.koreanFont != null)
                { text.font = FontLoader.Instance.koreanFont; text.fontSharedMaterial = text.font.material; }
                else { text.font = _font; text.fontSharedMaterial = _material; text.fontSize = _size; }
                return true;
            }
        }
        private sealed class BookState
        {
            private readonly WeakReference<PaperUI> _target;
            private readonly PaperBookData _source;
            private PaperBookData _localized;
            internal BookState(PaperUI paper) { _target = new WeakReference<PaperUI>(paper); _source = paper.Data; }
            internal bool Apply(bool ko)
            {
                if (!_target.TryGetTarget(out var paper)) return false;
                if (!ReferenceEquals(paper.Data, _source) && !ReferenceEquals(paper.Data, _localized)) return true;
                if (ko && _localized == null) _localized = ModHelper.ParsePaperBook(BookJson[_source.id]);
                paper.ReplaceData(ko ? _localized : _source);
                return true;
            }
        }
        private static string Translate(string value)
        {
            if (value == null || !Translations.TryGetValue(value, out var translation))
            {
                if (value != null) foreach (var template in Templates)
                {
                    var count = value.Length - template.Prefix.Length - template.Suffix.Length;
                    if (count <= 0 || !value.StartsWith(template.Prefix, StringComparison.Ordinal) || !value.EndsWith(template.Suffix, StringComparison.Ordinal)) continue;
                    var numeric = true;
                    for (var i = template.Prefix.Length; i < template.Prefix.Length + count; i++) if (value[i] < '0' || value[i] > '9') { numeric = false; break; }
                    if (numeric) return template.KoPrefix + value.Substring(template.Prefix.Length, count) + template.KoSuffix;
                }
                return value;
            }
            return translation;
        }
        private sealed class Template
        {
            internal readonly string Prefix, Suffix, KoPrefix, KoSuffix;
            internal Template(string source, string ko)
            {
                var sourceAt = source.IndexOf("{0}", StringComparison.Ordinal); var koAt = ko.IndexOf("{0}", StringComparison.Ordinal);
                Prefix = source.Substring(0, sourceAt); Suffix = source.Substring(sourceAt + 3);
                KoPrefix = ko.Substring(0, koAt); KoSuffix = ko.Substring(koAt + 3);
            }
        }
    }
}
