using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine.Events;

namespace ProbablyStolenKo
{
    // Bound source: InteriorExpansion 32ecf651635f54e8aa2fc59fcabe9d657bd6c325c01f0b11e5656c991bcd79b3.
    // A projected string has the ORIGINAL contents. Its reference carries an owned render recipe;
    // only TMP display sinks evaluate it. Save data, generated-name sets, client identities,
    // battle journals, notification colors and UI IDs consequently retain the original bytes.
    internal sealed class ClaimsDisplayOverlay
    {
        internal const string TargetModId = "yexiaoyang.InteriorExpansion";
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        private Harmony _harmony;
        private static LoadedMod _loaded;
        private static Func<object, string> _name;
        private static Func<string, string> _text;
        private static FieldInfo _document, _soldiers;
        private static FieldInfo _soldierId, _identity, _chinese, _english, _custom, _fighterName, _fighterId, _fighterPlayer;
        private static MethodInfo _nameGetter;
        private static ConditionalWeakTable<object, NameProof> Names = new ConditionalWeakTable<object, NameProof>();
        private static ConditionalWeakTable<string, Projection> Sources = new ConditionalWeakTable<string, Projection>();
        private static readonly Dictionary<TMP_Text, Visual> Visuals = new Dictionary<TMP_Text, Visual>();
        private static readonly Dictionary<MethodInfo, MethodInfo> Calls = new Dictionary<MethodInfo, MethodInfo>();
        private static readonly HashSet<MethodBase> NameReaders = new HashSet<MethodBase>();
        private static string _locale;
        private static bool _writing, _restoring;
        private static int _nextPruneFrame;
        private static FieldInfo _writerField, _showedEvent, _startedEvent, _disappearedEvent;
        private static Func<TextBubble, bool> _isShowing;
        private static Action<TextBubble, string> _setCompletedText;
        private static Func<object, string> _traitName, _traitDescription, _traitEffect;
        private static Func<object, string, string> _traitFor;
        private static bool _renderingTrait;
        private static FieldInfo _hoverMessage;
        private static readonly List<HoverCache> Hovers = new List<HoverCache>();
        private static Projection _writerProjection;
        private static Dialogue _writerDialogue;
        private static string _writerRaw, _writerLast;
        private static bool _pendingWriter;
        private static WeakReference<CompletionRestore> _completion;
        private static CompletionRestore OwnedCompletion => _completion != null && _completion.TryGetTarget(out var value) ? value : null;

        internal void Apply(LoadedMod loaded)
        {
            if (_harmony != null) return;
            if (loaded?.Manifest?.ID != TargetModId) throw new ArgumentException("Claims display overlay requires its owning mod.", nameof(loaded));
            var assembly = loaded.Assembly ?? throw new ArgumentException("Claims assembly is not loaded.", nameof(loaded));
            var soldier = assembly.GetType("Yexiaoyang.InteriorExpansion.SoldierRecord", true);
            var fighter = assembly.GetType("Yexiaoyang.InteriorExpansion.DistrictFighter", true);
            var service = assembly.GetType("Yexiaoyang.InteriorExpansion.SoldierService", true);
            OwnedCompletion?.Cancel();
            var harmony = new Harmony("probably-stolen-ko-localization.claims-display");
            try
            {
                _loaded = loaded;
                _soldierId = Field(soldier, "Id");
                _identity = Field(soldier, "IdentityId"); _chinese = Field(soldier, "ChineseName");
                _english = Field(soldier, "EnglishName"); _custom = Field(soldier, "CustomName");
                _fighterName = Field(fighter, "Name"); _fighterId = Field(fighter, "Id"); _fighterPlayer = Field(fighter, "Player");
                _nameGetter = soldier.GetProperty("Name", All)?.GetGetMethod(true) ?? throw new MissingMemberException("SoldierRecord.Name");
                var getter = new DynamicMethod("ClaimsRawSoldierName", typeof(string), new[] { typeof(object) }, typeof(ClaimsDisplayOverlay), true);
                var il = getter.GetILGenerator(); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, soldier); il.Emit(OpCodes.Call, _nameGetter); il.Emit(OpCodes.Ret);
                _name = (Func<object, string>)getter.CreateDelegate(typeof(Func<object, string>));
                _text = (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>),
                    assembly.GetType("Yexiaoyang.InteriorExpansion.RoomUiText", true).GetMethod("Get", All));
                _document = Field(service, "document"); _soldiers = Field(_document.FieldType, "Soldiers");
                AddCalls();
                SetupTraits(assembly);
                var methods = new HashSet<MethodBase>();
                AddRoutes(SourceReaders, NameReaders); foreach (var method in NameReaders) methods.Add(method);
                AddRoutes(CompositionReaders, methods);
                foreach (var method in methods) harmony.Patch(method, transpiler: Hook(nameof(Rewrite)));
                foreach (var constructor in assembly.GetType("Yexiaoyang.InteriorExpansion.SoldierTraitStrip", true).GetConstructors(All))
                    harmony.Patch(constructor, transpiler: Hook(nameof(Rewrite)));
                harmony.Patch(assembly.GetType("Yexiaoyang.InteriorExpansion.RoomUiText", true).GetMethod("Format", All), postfix: Hook(nameof(AfterNamedFormat)));
                harmony.Patch(assembly.GetType("Yexiaoyang.InteriorExpansion.DistrictService", true).GetMethod("Format", All), postfix: Hook(nameof(AfterDistrictFormat)));
                harmony.Patch(assembly.GetType("Yexiaoyang.InteriorExpansion.FactoryFirstVisit", true).GetMethod("Text", All), postfix: Hook(nameof(AfterFactoryText)));
                harmony.Patch(assembly.GetType("Yexiaoyang.InteriorExpansion.SoldierTraitText", true).GetMethod("For", All),
                    prefix: Hook(nameof(BeforeTraitFor)), postfix: Hook(nameof(AfterTraitFor)), transpiler: Hook(nameof(TraitMarkers)));
                // Native methods compose raw Claims strings with punctuation/tags before TMP.
                // Keep their original contents and their exact color/identifier operands.
                harmony.Patch(typeof(StartOfDayUIManager).GetMethod("InitPanel", All), transpiler: Hook(nameof(Rewrite)));
                harmony.Patch(typeof(RecorderUIManager).GetMethod("RefreshUI", All), transpiler: Hook(nameof(Rewrite)));
                harmony.Patch(typeof(DialogUIManager).GetMethod("RemoveTag", All), transpiler: Hook(nameof(Rewrite)));
                harmony.Patch(typeof(DialogUIManager).GetMethod("DisplayClientText", All), transpiler: Hook(nameof(NativeDialogue)));
                _writerField = Field(typeof(TextBubble), "typewriter");
                var showing = _writerField.FieldType.GetProperty("isShowingText") ?? throw new MissingMemberException("TypewriterCore.isShowingText");
                var bubble = Expression.Parameter(typeof(TextBubble), "bubble");
                _isShowing = Expression.Lambda<Func<TextBubble, bool>>(Expression.Property(Expression.Field(bubble, _writerField), showing), bubble).Compile();
                var animator = Expression.Property(Expression.Field(bubble, _writerField), _writerField.FieldType.GetProperty("TextAnimator", All));
                var rendered = Expression.Parameter(typeof(string), "rendered");
                _setCompletedText = Expression.Lambda<Action<TextBubble, string>>(
                    Expression.Call(animator, animator.Type.GetMethod("SetText", new[] { typeof(string) }), rendered), bubble, rendered).Compile();
                _showedEvent = Field(_writerField.FieldType, "onTextShowed");
                _startedEvent = Field(_writerField.FieldType, "onTypewriterStart");
                _disappearedEvent = Field(_writerField.FieldType, "onTextDisappeared");
                var textPrefix = Hook(nameof(BeforeText)); textPrefix.priority = Priority.Last;
                harmony.Patch(typeof(TMP_Text).GetProperty("text").SetMethod, prefix: textPrefix, finalizer: Hook(nameof(AfterText)));
                harmony.Patch(typeof(TMP_Text).GetMethod("SetText", new[] { typeof(string), typeof(bool) }), prefix: textPrefix, finalizer: Hook(nameof(AfterText)));
                _harmony = harmony;
            }
            catch
            {
                harmony.UnpatchAll(harmony.Id); Clear(); throw;
            }
        }

        private static FieldInfo Field(Type type, string name) => type.GetField(name, All) ?? throw new MissingFieldException(type.FullName, name);
        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(ClaimsDisplayOverlay), name);
        private static void AddRoutes(string[] routes, HashSet<MethodBase> result)
        {
            foreach (var route in routes)
            {
                int split = route.IndexOf('|');
                var type = _loaded.Assembly.GetType(route.Substring(0, split), true);
                string name = route.Substring(split + 1); bool found = false;
                foreach (var method in type.GetMethods(All))
                    if (method.Name == name) { result.Add(method); found = true; }
                if (!found) throw new MissingMethodException(type.FullName, name);
            }
        }

        // No patch on Name/DefaultName, rename, filtering, sorting or the writable name editor.
        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            bool names = NameReaders.Contains(__originalMethod);
            foreach (var instruction in instructions)
            {
                if (names && instruction.Calls(_nameGetter))
                { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(SourceName)); }
                else if (names && instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, _fighterName))
                { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(SourceFighter)); }
                else if (instruction.opcode == OpCodes.Stfld && Equals(instruction.operand, _hoverMessage))
                { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(StoreHover)); }
                else if (instruction.Calls(_text.Method) &&
                    ((__originalMethod.DeclaringType.FullName == "Yexiaoyang.InteriorExpansion.CommandNightReports" && __originalMethod.Name == "Add") ||
                     (__originalMethod.DeclaringType.FullName == "Yexiaoyang.InteriorExpansion.TacticalBattleView" && __originalMethod.Name == "Text") ||
                     (__originalMethod.DeclaringType.FullName == "Yexiaoyang.InteriorExpansion.TacticalBattleBriefing" && __originalMethod.Name == "Format")))
                { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(TemplateSource)); }
                else if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                    instruction.operand is MethodInfo call && Calls.TryGetValue(call, out var replacement))
                { instruction.opcode = OpCodes.Call; instruction.operand = replacement; }
                yield return instruction;
            }
        }
        private static string TemplateSource(string key)
        {
            string raw = _text(key);
            return raw == null ? null : Track(new string(raw.AsSpan()), () => _text(key));
        }
        private static IEnumerable<CodeInstruction> NativeDialogue(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            int shows = 0;
            foreach (var instruction in Rewrite(instructions, __originalMethod))
            {
                if (instruction.operand is MethodInfo method && method.Name == "ShowText" &&
                    method.DeclaringType.FullName == "Febucci.UI.Core.TypewriterCore")
                {
                    shows++;
                    // Only the display argument is evaluated. Dialogue.plainText and the history
                    // producer above this call remain immutable raw source strings.
                    var project = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(RenderWriter)));
                    project.MoveLabelsFrom(instruction);
                    project.blocks.AddRange(instruction.blocks); instruction.blocks.Clear();
                    yield return project;
                }
                yield return instruction;
            }
            if (shows != 1) throw new InvalidOperationException("Unsupported Claims native typewriter display contract.");
        }
        private static string RenderWriter(string raw)
        {
            _writerProjection = Find(raw); _writerRaw = raw;
            _writerDialogue = DialogUIManager.Instance?.currentDialog;
            _pendingWriter = _writerProjection != null;
            return _writerLast = _writerProjection == null ? raw : _writerProjection.Read();
        }
        private static void RefreshWriter(bool restoring = false)
        {
            _pendingWriter = false;
            var ui = DialogUIManager.Instance;
            if (_writerProjection == null || ui == null || !ReferenceEquals(ui.currentDialog, _writerDialogue) ||
                ui.currentDialog.plainText != _writerRaw || ui.clientBubble == null || ui.clientBubble.textfield == null ||
                !ui.clientBubble.gameObject.activeInHierarchy) return;
            bool showing = _isShowing(ui.clientBubble);
            if (showing && !restoring) { _pendingWriter = true; return; }
            string canonical = _writerProjection.Read();
            if (showing)
            {
                if (canonical == _writerLast) return;
                var writer = _writerField.GetValue(ui.clientBubble);
                OwnedCompletion?.Cancel();
                _completion = new WeakReference<CompletionRestore>(new CompletionRestore(ui, _writerDialogue, ui.clientBubble, _writerRaw, _writerLast, canonical,
                    (UnityEvent)_showedEvent.GetValue(writer), (UnityEvent)_startedEvent.GetValue(writer), (UnityEvent)_disappearedEvent.GetValue(writer), _setCompletedText));
                return;
            }
            var label = ui.clientBubble.textfield;
            if (label.text != _writerLast && label.text != _writerRaw) return;
            _setCompletedText(ui.clientBubble, canonical); _writerLast = canonical;
        }

        // During a native animation only a one-shot native completion listener may outlive
        // Restore. It holds weak native views and plain already-rendered strings, never a
        // foreign-mod object/delegate, render recipe, reflection field or frame callback.
        private sealed class CompletionRestore
        {
            private WeakReference<DialogUIManager> _ui;
            private WeakReference<Dialogue> _dialogue;
            private WeakReference<TextBubble> _bubble;
            private WeakReference<UnityEvent> _showed, _started, _disappeared;
            private UnityAction _complete, _cancel;
            private Action<TextBubble, string> _setText;
            private string _raw, _expected, _canonical;
            internal CompletionRestore(DialogUIManager ui, Dialogue dialogue, TextBubble bubble, string raw, string expected, string canonical,
                UnityEvent showed, UnityEvent started, UnityEvent disappeared, Action<TextBubble, string> setText)
            {
                _ui = new WeakReference<DialogUIManager>(ui); _dialogue = new WeakReference<Dialogue>(dialogue); _bubble = new WeakReference<TextBubble>(bubble);
                _showed = new WeakReference<UnityEvent>(showed); _started = new WeakReference<UnityEvent>(started); _disappeared = new WeakReference<UnityEvent>(disappeared);
                _raw = raw; _expected = expected; _canonical = canonical; _complete = Complete; _cancel = Cancel;
                _setText = setText;
                showed.AddListener(_complete); started.AddListener(_cancel); disappeared.AddListener(_cancel);
            }
            private void Complete()
            {
                if (!ReferenceEquals(OwnedCompletion, this)) { Cancel(); return; }
                try
                {
                    if (_ui.TryGetTarget(out var ui) && ui != null && _dialogue.TryGetTarget(out var dialogue) && _bubble.TryGetTarget(out var bubble) && bubble != null &&
                        ReferenceEquals(DialogUIManager.Instance, ui) && ReferenceEquals(ui.currentDialog, dialogue) && ReferenceEquals(ui.clientBubble, bubble) &&
                        bubble.gameObject.activeInHierarchy && bubble.textfield != null && (bubble.textfield.text == _expected || bubble.textfield.text == _raw))
                        _setText(bubble, _canonical);
                }
                finally { Cancel(); }
            }
            internal void Cancel()
            {
                if (_showed != null && _showed.TryGetTarget(out var showed)) showed.RemoveListener(_complete);
                if (_started != null && _started.TryGetTarget(out var started)) started.RemoveListener(_cancel);
                if (_disappeared != null && _disappeared.TryGetTarget(out var disappeared)) disappeared.RemoveListener(_cancel);
                _ui = null; _dialogue = null; _bubble = null; _showed = _started = _disappeared = null;
                _complete = _cancel = null; _raw = _expected = _canonical = null;
                _setText = null;
                if (ReferenceEquals(OwnedCompletion, this)) _completion = null;
            }
        }


        private static string SourceName(object soldier)
        {
            if (soldier == null) return null;
            string raw = _name(soldier);
            if (!string.IsNullOrWhiteSpace((string)_custom.GetValue(soldier))) return raw;
            if (!Names.TryGetValue(soldier, out var proof))
            {
                string identity = (string)_identity.GetValue(soldier), chinese = (string)_chinese.GetValue(soldier), english = (string)_english.GetValue(soldier);
                string korean = identity == "yexiaoyang_vip" ? "예샤오양" : FactoryName(identity, chinese, english);
                if (korean == null) return raw;
                proof = new NameProof(soldier, identity, chinese, english, korean); Names.Add(soldier, proof);
            }
            return proof.Source(raw);
        }

        private static string SourceFighter(object fighter)
        {
            string raw = (string)_fighterName.GetValue(fighter);
            if (Find(raw) != null || !(bool)_fighterPlayer.GetValue(fighter)) return raw;
            // Hydrated roster fighters are linked by immutable soldier ID, never by name matching.
            string id = (string)_fighterId.GetValue(fighter);
            var document = _document.GetValue(null);
            if (document == null || !(_soldiers.GetValue(document) is IEnumerable roster)) return raw;
            foreach (var soldier in roster)
                if ((string)_soldierId.GetValue(soldier) == id && _name(soldier) == raw)
                    return SourceName(soldier);
            return raw;
        }

        private sealed class NameProof
        {
            private readonly object _soldier;
            private readonly string _id, _cn, _en, _ko;
            private readonly Projection _projection;
            private string _raw, _source;
            internal NameProof(object soldier, string id, string cn, string en, string ko)
            { _soldier = soldier; _id = id; _cn = cn; _en = en; _ko = ko; _projection = new Projection(Render); }
            internal string Source(string raw)
            {
                if (raw == null) return null;
                if (_source == null || raw != _raw)
                {
                    _raw = raw;
                    // Reference provenance must not leak onto an interned/raw/custom string with the
                    // same spelling. This one cached copy is an output token, not a stored rename.
                    _source = new string(raw.AsSpan()); Attach(_source, _projection);
                }
                return _source;
            }
            private string Render()
            {
                string raw = _name(_soldier);
                if (!Korean || !string.IsNullOrWhiteSpace((string)_custom.GetValue(_soldier)) ||
                    (string)_identity.GetValue(_soldier) != _id || (string)_chinese.GetValue(_soldier) != _cn || (string)_english.GetValue(_soldier) != _en) return raw;
                return _id == "yexiaoyang_vip" ? _text("yexiaoyang.character.name") : _ko;
            }
        }

        // Current setters: EnsureCandidates/EnsureTutorialRecruit assign both base-name fields;
        // TryRename writes ONLY CustomName, with rollback on save failure. A complete exact
        // bilingual pool pair plus an original ordinary identity is therefore a factory witness
        // for loaded saves too. Unknown identities, one-sided matches and old unmatched names
        // have no provable pool/style provenance and are intentionally left verbatim.
        private static string FactoryName(string identity, string chinese, string english)
        {
            if (!OrdinaryIdentities.Contains(identity) || chinese == null || english == null) return null;
            int space = english.IndexOf(' ');
            if (space <= 0 || space == english.Length - 1 || english.IndexOf(' ', space + 1) >= 0) return null;
            string first = english.Substring(0, space), second = english.Substring(space + 1);
            foreach (var last in ChineseSurnames)
            {
                if (last.English != first || !chinese.StartsWith(last.Chinese, StringComparison.Ordinal)) continue;
                foreach (var given in ChineseGiven)
                    if (given.English == second && chinese == last.Chinese + given.Chinese) return last.Korean + " " + given.Korean;
            }
            foreach (var given in WesternFirst)
            {
                if (given.English != first || !chinese.StartsWith(given.Chinese + "·", StringComparison.Ordinal)) continue;
                foreach (var last in WesternLast)
                    if (last.English == second && chinese == given.Chinese + "·" + last.Chinese) return given.Korean + " " + last.Korean;
            }
            return null;
        }

        private sealed class Projection
        {
            internal readonly Func<string> Read;
            internal Projection(Func<string> read) { Read = read; }
        }
        private readonly struct Part
        {
            private readonly object _raw;
            private readonly Projection _projection;
            internal Part(object raw) { _raw = raw; _projection = Find(raw as string); }
            internal object Value => _projection == null ? _raw : _projection.Read();
        }
        private static Projection Find(string value) => value != null && Sources.TryGetValue(value, out var projection) ? projection : null;
        private static bool Has(object value) => value is string text && Find(text) != null;
        private static string Read(string raw, Projection projection) => projection == null ? raw : projection.Read();
        private static string Attach(string raw, Projection projection)
        {
            if (!string.IsNullOrEmpty(raw))
            {
                // String.Concat/Replace/Trim may return an input reference. Do not attach a
                // contextual recipe to a token already shared by a different display edge.
                if (Sources.TryGetValue(raw, out var existing))
                {
                    if (ReferenceEquals(existing, projection)) return raw;
                    raw = new string(raw.AsSpan());
                }
                Sources.Add(raw, projection);
            }
            return raw;
        }
        private static string Track(string raw, Func<string> render) => Attach(raw, new Projection(render));
        private static bool Korean => !_restoring && (LocHelper.GetCurrentLocaleCode() ?? _locale ?? "").StartsWith("ko", StringComparison.OrdinalIgnoreCase);

        private static void AfterNamedFormat(string __0, ValueTuple<string, object>[] __1, ref string __result)
        {
            if (__1 == null) return;
            bool tracked = false; foreach (var value in __1) if (Has(value.Item2)) { tracked = true; break; }
            if (tracked) __result = TrackNamed(__0, __1, __result);
        }
        private static string TrackNamed(string key, ValueTuple<string, object>[] values, string raw)
        {
            var names = new string[values.Length]; var parts = new Part[values.Length];
            for (int i = 0; i < parts.Length; i++) { names[i] = values[i].Item1; parts[i] = new Part(values[i].Item2); }
            return Track(raw, () => Regex.Replace(_text(key) ?? "", @"\{([A-Za-z][A-Za-z0-9_]*)\}", match =>
            {
                for (int i = 0; i < names.Length; i++) if (names[i] == match.Groups[1].Value)
                    return Convert.ToString(parts[i].Value, CultureInfo.InvariantCulture) ?? "";
                return match.Value;
            }));
        }
        private static void AfterDistrictFormat(string __0, object[] __1, ref string __result)
        {
            if (HasParts(__1)) __result = TrackDistrict(__0, Parts(__1), __result);
        }
        private static string TrackDistrict(string key, Part[] parts, string raw)
        {
            return Track(raw, () => string.Format(_text("yexiaoyang.district." + key), Values(parts)));
        }
        private static void AfterFactoryText(string __0, ref string __result)
        { __result = Track(new string((__result ?? "").AsSpan()), () => _text("yexiaoyang.factory.visit." + __0)); }
        private static bool HasParts(object[] values)
        { if (values != null) foreach (var value in values) if (Has(value)) return true; return false; }
        private static Part[] Parts(object[] values)
        { var parts = new Part[values.Length]; for (int i = 0; i < parts.Length; i++) parts[i] = new Part(values[i]); return parts; }
        private static object[] Values(Part[] parts)
        { var values = new object[parts.Length]; for (int i = 0; i < values.Length; i++) values[i] = parts[i].Value; return values; }

        private static string Concat2(string a, string b)
        {
            string raw = string.Concat(a, b); var pa = Find(a); var pb = Find(b);
            return pa == null && pb == null ? raw : TrackConcat2(raw, a, b, pa, pb);
        }
        private static string Concat3(string a, string b, string c)
        {
            string raw = string.Concat(a, b, c); var pa = Find(a); var pb = Find(b); var pc = Find(c);
            return pa == null && pb == null && pc == null ? raw : TrackConcat3(raw, a, b, c, pa, pb, pc);
        }
        private static string Concat4(string a, string b, string c, string d)
        {
            string raw = string.Concat(a, b, c, d); var pa = Find(a); var pb = Find(b); var pc = Find(c); var pd = Find(d);
            return pa == null && pb == null && pc == null && pd == null ? raw : TrackConcat4(raw, a, b, c, d, pa, pb, pc, pd);
        }
        private static string TrackConcat2(string raw, string a, string b, Projection pa, Projection pb)
            => Track(raw, () => string.Concat(Read(a, pa), Read(b, pb)));
        private static string TrackConcat3(string raw, string a, string b, string c, Projection pa, Projection pb, Projection pc)
            => Track(raw, () => string.Concat(Read(a, pa), Read(b, pb), Read(c, pc)));
        private static string TrackConcat4(string raw, string a, string b, string c, string d, Projection pa, Projection pb, Projection pc, Projection pd)
            => Track(raw, () => string.Concat(Read(a, pa), Read(b, pb), Read(c, pc), Read(d, pd)));
        private static string ConcatArray(string[] values)
        { string raw = string.Concat(values); return HasParts(values) ? TrackCombined(raw, Parts(values)) : raw; }
        private static string ConcatEnumerable(IEnumerable<string> values) => Combine(values, "");
        private static string JoinArray(string separator, string[] values)
        { string raw = string.Join(separator, values); return HasParts(values) ? TrackJoin(raw, separator, Parts(values)) : raw; }
        private static string JoinEnumerable(string separator, IEnumerable<string> values) => Combine(values, separator ?? "");
        private static string Combine(IEnumerable<string> values, string separator)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            var text = new StringBuilder(); List<Part> parts = null; bool first = true;
            foreach (var value in values)
            {
                if (!first) { text.Append(separator); if (parts != null) parts.Add(new Part(separator)); }
                first = false;
                if (parts == null && Find(value) != null) { parts = new List<Part>(); parts.Add(new Part(text.ToString())); }
                text.Append(value); if (parts != null) parts.Add(new Part(value));
            }
            string raw = text.ToString();
            return parts == null ? raw : TrackCombined(raw, parts.ToArray());
        }
        private static string TrackCombined(string raw, Part[] captured)
        {
            return Track(raw, () => { var result = new StringBuilder(); foreach (var part in captured) result.Append(part.Value); return result.ToString(); });
        }
        private static string TrackJoin(string raw, string separator, Part[] parts)
            => Track(raw, () => string.Join(separator, Values(parts)));
        private static string Format1(string format, object a)
        {
            string raw = string.Format(format, a); var template = Find(format);
            return template == null && !Has(a) ? raw : TrackFormat1(raw, format, template, new Part(a));
        }
        private static string Format2(string format, object a, object b)
        {
            string raw = string.Format(format, a, b); var template = Find(format);
            return template == null && !Has(a) && !Has(b) ? raw : TrackFormat2(raw, format, template, new Part(a), new Part(b));
        }
        private static string Format3(string format, object a, object b, object c)
        {
            string raw = string.Format(format, a, b, c); var template = Find(format);
            return template == null && !Has(a) && !Has(b) && !Has(c) ? raw : TrackFormat3(raw, format, template, new Part(a), new Part(b), new Part(c));
        }
        private static string FormatArray(string format, object[] values)
        {
            string raw = string.Format(format, values); var template = Find(format);
            return template == null && !HasParts(values) ? raw : TrackFormatArray(raw, format, template, Parts(values));
        }
        private static string TrackFormat1(string raw, string format, Projection template, Part a)
            => Track(raw, () => string.Format(Read(format, template), a.Value));
        private static string TrackFormat2(string raw, string format, Projection template, Part a, Part b)
            => Track(raw, () => string.Format(Read(format, template), a.Value, b.Value));
        private static string TrackFormat3(string raw, string format, Projection template, Part a, Part b, Part c)
            => Track(raw, () => string.Format(Read(format, template), a.Value, b.Value, c.Value));
        private static string TrackFormatArray(string raw, string format, Projection template, Part[] parts)
            => Track(raw, () => string.Format(Read(format, template), Values(parts)));
        private static string Replace(string text, string oldValue, string newValue)
        {
            string raw = text.Replace(oldValue, newValue); var source = Find(text); var replacement = Find(newValue);
            return source == null && replacement == null ? raw : TrackReplace(raw, text, source, oldValue, newValue, replacement);
        }
        private static string TrackReplace(string raw, string text, Projection source, string oldValue, string newValue, Projection replacement)
            => Track(raw, () => Read(text, source).Replace(oldValue, Read(newValue, replacement)));
        private static string Trim(string text)
        { string raw = text.Trim(); var source = Find(text); return source == null ? raw : TrackTrim(raw, source); }
        private static string TrimEnd(string text, char[] chars)
        { string raw = text.TrimEnd(chars); var source = Find(text); return source == null ? raw : TrackTrimEnd(raw, source, chars); }
        private static string RegexReplace(string text, string pattern, string replacement)
        { string raw = Regex.Replace(text, pattern, replacement); var source = Find(text); return source == null ? raw : TrackRegex(raw, source, pattern, replacement); }
        private static string TrackTrim(string raw, Projection source) => Track(raw, () => source.Read().Trim());
        private static string TrackTrimEnd(string raw, Projection source, char[] chars) => Track(raw, () => source.Read().TrimEnd(chars));
        private static string TrackRegex(string raw, Projection source, string pattern, string replacement)
            => Track(raw, () => Regex.Replace(source.Read(), pattern, replacement));

        private static void AddCalls()
        {
            Map("Concat", new[] { typeof(string), typeof(string) }, nameof(Concat2));
            Map("Concat", new[] { typeof(string), typeof(string), typeof(string) }, nameof(Concat3));
            Map("Concat", new[] { typeof(string), typeof(string), typeof(string), typeof(string) }, nameof(Concat4));
            Map("Concat", new[] { typeof(string[]) }, nameof(ConcatArray));
            Map("Concat", new[] { typeof(IEnumerable<string>) }, nameof(ConcatEnumerable));
            Map("Join", new[] { typeof(string), typeof(string[]) }, nameof(JoinArray));
            Map("Join", new[] { typeof(string), typeof(IEnumerable<string>) }, nameof(JoinEnumerable));
            Map("Format", new[] { typeof(string), typeof(object) }, nameof(Format1));
            Map("Format", new[] { typeof(string), typeof(object), typeof(object) }, nameof(Format2));
            Map("Format", new[] { typeof(string), typeof(object), typeof(object), typeof(object) }, nameof(Format3));
            Map("Format", new[] { typeof(string), typeof(object[]) }, nameof(FormatArray));
            Map("Replace", new[] { typeof(string), typeof(string) }, nameof(Replace));
            Map("Trim", Type.EmptyTypes, nameof(Trim));
            Map("TrimEnd", new[] { typeof(char[]) }, nameof(TrimEnd));
            Calls.Add(typeof(Regex).GetMethod("Replace", new[] { typeof(string), typeof(string), typeof(string) }), AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(RegexReplace)));
        }
        private static void Map(string name, Type[] arguments, string replacement)
        { Calls.Add(typeof(string).GetMethod(name, arguments) ?? throw new MissingMethodException("String." + name), AccessTools.Method(typeof(ClaimsDisplayOverlay), replacement)); }

        private static void SetupTraits(Assembly assembly)
        {
            var definition = assembly.GetType("Yexiaoyang.InteriorExpansion.SoldierTraitDef", true);
            _hoverMessage = Field(assembly.GetType("Yexiaoyang.InteriorExpansion.SoldierTraitHover", true), "Message");
            var name = definition.GetProperty("Name").GetGetMethod();
            var description = definition.GetProperty("Description").GetGetMethod();
            var effect = definition.GetProperty("Effect").GetGetMethod();
            _traitName = InstanceGetter(name); _traitDescription = InstanceGetter(description); _traitEffect = InstanceGetter(effect);
            Calls.Add(name, AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(TraitNameSource)));
            Calls.Add(description, AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(TraitDescriptionSource)));
            Calls.Add(effect, AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(TraitEffectSource)));
            var method = assembly.GetType("Yexiaoyang.InteriorExpansion.SoldierTraitText", true).GetMethod("For", All);
            var soldier = Expression.Parameter(typeof(object), "soldier"); var text = Expression.Parameter(typeof(string), "text");
            _traitFor = Expression.Lambda<Func<object, string, string>>(
                Expression.Call(method, Expression.Convert(soldier, method.GetParameters()[0].ParameterType), text), soldier, text).Compile();
        }
        private static Func<object, string> InstanceGetter(MethodInfo method)
        {
            var value = Expression.Parameter(typeof(object), "value");
            return Expression.Lambda<Func<object, string>>(Expression.Call(Expression.Convert(value, method.DeclaringType), method), value).Compile();
        }
        private static string TraitNameSource(object definition) => TraitSource(definition, _traitName);
        private static string TraitDescriptionSource(object definition) => TraitSource(definition, _traitDescription);
        private static string TraitEffectSource(object definition) => TraitSource(definition, _traitEffect);
        private static string TraitSource(object definition, Func<object, string> getter)
        {
            string raw = getter(definition);
            return raw == null ? null : Track(new string(raw.AsSpan()), () => getter(definition));
        }
        private static void BeforeTraitFor(string __1, out Projection __state)
        { __state = _renderingTrait ? null : Find(__1); }
        private static void AfterTraitFor(object __0, Projection __state, ref string __result)
        {
            if (__state != null) __result = TrackTraitResult(__result, __0, __state);
        }
        private static string TrackTraitResult(string raw, object soldier, Projection template)
            => Track(raw, () => RenderTrait(soldier, template));
        private static string RenderTrait(object soldier, Projection template)
        {
            bool previous = _renderingTrait; _renderingTrait = true;
            try { return _traitFor(soldier, template.Read()); }
            finally { _renderingTrait = previous; }
        }
        private sealed class HoverCache
        {
            internal WeakReference<object> Hover;
            internal string Source;
            internal Projection Projection;
        }
        private static void StoreHover(object hover, string source)
        {
            _hoverMessage.SetValue(hover, source);
            var projection = Find(source);
            if (projection != null) Hovers.Add(new HoverCache { Hover = new WeakReference<object>(hover), Source = source, Projection = projection });
        }
        private static void RestoreHoverCaches()
        {
            foreach (var cache in Hovers)
                if (cache.Hover.TryGetTarget(out var hover) && ReferenceEquals(_hoverMessage.GetValue(hover), cache.Source))
                    _hoverMessage.SetValue(hover, cache.Projection.Read());
        }

        // Only the FINAL four String.Replace calls in For consume pronoun markers. The two
        // preceding regex paths and their matching/control operands remain byte-for-byte original.
        private static IEnumerable<CodeInstruction> TraitMarkers(IEnumerable<CodeInstruction> instructions)
        {
            var replace = typeof(string).GetMethod("Replace", new[] { typeof(string), typeof(string) }); int count = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(replace)) { count++; instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(ClaimsDisplayOverlay), nameof(ReplaceMarker)); }
                yield return instruction;
            }
            if (count != 4) throw new InvalidOperationException("Unsupported Claims trait marker contract.");
        }
        private static string ReplaceMarker(string text, string marker, string pronoun)
        {
            if (Korean)
            {
                bool female = pronoun == "she" || pronoun == "She" || pronoun == "her";
                if (marker == "{subject}" || marker == "{Subject}" || marker == "{object}") pronoun = female ? "그녀" : "그";
                else if (marker == "{possessive}") pronoun = female ? "그녀의" : "그의";
            }
            return text.Replace(marker, pronoun);
        }

        private sealed class Visual
        {
            internal Projection Projection;
            internal string Last;
        }
        private static void BeforeText(TMP_Text __instance, ref string __0, out bool __state)
        {
            __state = false;
            if (_writing || _loaded == null) return;
            var projection = Find(__0);
            if (projection == null || __instance.GetComponentInParent<TMP_InputField>() != null) { Visuals.Remove(__instance); return; }
            __0 = projection.Read();
            if (!Visuals.TryGetValue(__instance, out var visual)) Visuals.Add(__instance, visual = new Visual());
            visual.Projection = projection; visual.Last = __0;
            // SetText can delegate to the property setter; nested calls must not discard
            // this binding merely because its evaluated result is deliberately untagged.
            _writing = true; __state = true;
        }
        private static void AfterText(bool __state) { if (__state) _writing = false; }
        // Called by the existing bridge, only after its native dictionaries and bindings are ready.
        internal void Refresh(string locale)
        {
            if (_loaded == null) return;
            if (_locale == locale) { if (_pendingWriter) RefreshWriter(); PruneVisuals(); return; }
            _locale = locale; RefreshVisuals(); RefreshWriter();
        }
        private static void PruneVisuals()
        {
            if ((Visuals.Count == 0 && Hovers.Count == 0) || UnityEngine.Time.frameCount < _nextPruneFrame) return;
            _nextPruneFrame = UnityEngine.Time.frameCount + 60;
            for (int i = Hovers.Count - 1; i >= 0; i--) if (!Hovers[i].Hover.TryGetTarget(out _)) Hovers.RemoveAt(i);
            List<TMP_Text> dead = null;
            foreach (var pair in Visuals)
                if (pair.Key == null || pair.Key.text != pair.Value.Last)
                {
                    if (dead == null) dead = new List<TMP_Text>();
                    dead.Add(pair.Key);
                }
            if (dead != null) foreach (var text in dead) Visuals.Remove(text);
        }
        private static void RefreshVisuals()
        {
            _writing = true;
            try
            {
                var dead = new List<TMP_Text>();
                foreach (var pair in Visuals)
                {
                    var text = pair.Key; var visual = pair.Value;
                    if (text == null || text.GetComponentInParent<TMP_InputField>() != null || text.text != visual.Last) { dead.Add(text); continue; }
                    string value = visual.Projection.Read(); if (text.text != value) text.text = value; visual.Last = value;
                }
                foreach (var text in dead) Visuals.Remove(text);
            }
            finally { _writing = false; }
        }
        internal void Restore()
        {
            try
            {
                if (_harmony != null) _harmony.UnpatchAll(_harmony.Id);
                // Parent restores original native text/bindings first; retained recipes now resolve
                // those dictionaries. Disable the Korean name projection without touching raw data.
                _restoring = true; RestoreHoverCaches(); RefreshVisuals(); RefreshWriter(restoring: true);
            }
            finally { _harmony = null; Clear(); }
        }
        private static void Clear()
        {
            _loaded = null; _name = null; _text = null; _document = _soldiers = null; _nameGetter = null;
            _soldierId = _identity = _chinese = _english = _custom = _fighterName = _fighterId = _fighterPlayer = null;
            _writerField = _showedEvent = _startedEvent = _disappearedEvent = null; _isShowing = null;
            _setCompletedText = null;
            _traitName = _traitDescription = _traitEffect = null; _traitFor = null; _renderingTrait = false;
            _hoverMessage = null; Hovers.Clear();
            _writerProjection = null; _writerDialogue = null; _writerRaw = _writerLast = null; _pendingWriter = false;
            Names = new ConditionalWeakTable<object, NameProof>(); Sources = new ConditionalWeakTable<string, Projection>();
            Visuals.Clear(); Calls.Clear(); NameReaders.Clear(); _locale = null; _writing = _restoring = false; _nextPruneFrame = 0;
        }

        private readonly struct NameToken
        {
            internal readonly string English, Chinese, Korean;
            internal NameToken(string english, string chinese, string korean) { English = english; Chinese = chinese; Korean = korean; }
        }
        private static readonly HashSet<string> OrdinaryIdentities = new HashSet<string>(StringComparer.Ordinal)
        {
            "lower_thug",
            "lower_adventurer",
            "lower_gangster",
            "space_adventurer",
            "security_reject",
            "corporate_bodyguard",
            "veteran_assassin",
            "security_officer",
            "senior_security_officer",
            "retired_army_officer",
        };

        private static readonly NameToken[] ChineseSurnames =
        {
            new NameToken("Zhao", "赵", "자오"),
            new NameToken("Qian", "钱", "첸"),
            new NameToken("Sun", "孙", "쑨"),
            new NameToken("Li", "李", "리"),
            new NameToken("Zhou", "周", "저우"),
            new NameToken("Wu", "吴", "우"),
            new NameToken("Zheng", "郑", "정"),
            new NameToken("Wang", "王", "왕"),
            new NameToken("Feng", "冯", "펑"),
            new NameToken("Chen", "陈", "천"),
            new NameToken("Wei", "卫", "웨이"),
            new NameToken("Jiang", "蒋", "장"),
            new NameToken("Shen", "沈", "선"),
            new NameToken("Han", "韩", "한"),
            new NameToken("Yang", "杨", "양"),
            new NameToken("Zhu", "朱", "주"),
            new NameToken("Qin", "秦", "친"),
            new NameToken("Xu", "许", "쉬"),
            new NameToken("He", "何", "허"),
            new NameToken("Lyu", "吕", "뤼"),
            new NameToken("Shi", "施", "스"),
            new NameToken("Zhang", "张", "장"),
            new NameToken("Kong", "孔", "쿵"),
            new NameToken("Cao", "曹", "차오"),
            new NameToken("Yan", "严", "옌"),
            new NameToken("Hua", "华", "화"),
            new NameToken("Jin", "金", "진"),
            new NameToken("Wei", "魏", "웨이"),
            new NameToken("Tao", "陶", "타오"),
            new NameToken("Jiang", "姜", "장"),
            new NameToken("Xie", "谢", "셰"),
            new NameToken("Zou", "邹", "쩌우"),
            new NameToken("Bai", "柏", "바이"),
            new NameToken("Zhang", "章", "장"),
            new NameToken("Yun", "云", "윈"),
            new NameToken("Su", "苏", "쑤"),
            new NameToken("Pan", "潘", "판"),
            new NameToken("Ge", "葛", "거"),
            new NameToken("Fan", "范", "판"),
            new NameToken("Peng", "彭", "펑"),
            new NameToken("Lu", "鲁", "루"),
            new NameToken("Wei", "韦", "웨이"),
            new NameToken("Ma", "马", "마"),
            new NameToken("Miao", "苗", "먀오"),
            new NameToken("Fang", "方", "팡"),
            new NameToken("Ren", "任", "런"),
            new NameToken("Yuan", "袁", "위안"),
            new NameToken("Liu", "柳", "류"),
            new NameToken("Tang", "唐", "탕"),
            new NameToken("Xue", "薛", "쉐"),
            new NameToken("Lei", "雷", "레이"),
            new NameToken("He", "贺", "허"),
            new NameToken("Ni", "倪", "니"),
            new NameToken("Tang", "汤", "탕"),
            new NameToken("Luo", "罗", "뤄"),
            new NameToken("Hao", "郝", "하오"),
            new NameToken("An", "安", "안"),
            new NameToken("Chang", "常", "창"),
            new NameToken("Fu", "傅", "푸"),
            new NameToken("Qi", "齐", "치"),
            new NameToken("Kang", "康", "캉"),
            new NameToken("Wu", "伍", "우"),
            new NameToken("Gu", "顾", "구"),
            new NameToken("Meng", "孟", "멍"),
            new NameToken("Huang", "黄", "황"),
            new NameToken("Mu", "穆", "무"),
            new NameToken("Xiao", "萧", "샤오"),
            new NameToken("Yin", "尹", "인"),
            new NameToken("Yao", "姚", "야오"),
            new NameToken("Shao", "邵", "샤오"),
            new NameToken("Wang", "汪", "왕"),
            new NameToken("Mao", "毛", "마오"),
            new NameToken("Ming", "明", "밍"),
            new NameToken("Dai", "戴", "다이"),
            new NameToken("Song", "宋", "쑹"),
            new NameToken("Xiong", "熊", "슝"),
            new NameToken("Dong", "董", "둥"),
            new NameToken("Liang", "梁", "량"),
            new NameToken("Du", "杜", "두"),
            new NameToken("Lan", "蓝", "란"),
            new NameToken("Jia", "贾", "자"),
            new NameToken("Jiang", "江", "장"),
            new NameToken("Guo", "郭", "궈"),
            new NameToken("Lin", "林", "린"),
            new NameToken("Xu", "徐", "쉬"),
            new NameToken("Gao", "高", "가오"),
            new NameToken("Xia", "夏", "샤"),
            new NameToken("Cai", "蔡", "차이"),
            new NameToken("Tian", "田", "톈"),
            new NameToken("Hu", "胡", "후"),
            new NameToken("Ye", "叶", "예"),
            new NameToken("Liu", "刘", "류"),
            new NameToken("Long", "龙", "룽"),
            new NameToken("Li", "黎", "리"),
            new NameToken("Qiao", "乔", "차오"),
            new NameToken("Wen", "闻", "원"),
            new NameToken("Tan", "谭", "탄"),
            new NameToken("Lu", "陆", "루"),
            new NameToken("Cui", "崔", "추이"),
            new NameToken("Shi", "石", "스"),
            new NameToken("Hong", "洪", "훙"),
            new NameToken("Cheng", "程", "청"),
        };

        private static readonly NameToken[] ChineseGiven =
        {
            new NameToken("Ming", "明", "밍"),
            new NameToken("Yuan", "远", "위안"),
            new NameToken("Chuan", "川", "촨"),
            new NameToken("Lin", "林", "린"),
            new NameToken("Yan", "岩", "옌"),
            new NameToken("Feng", "风", "펑"),
            new NameToken("An", "安", "안"),
            new NameToken("Ning", "宁", "닝"),
            new NameToken("Ping", "平", "핑"),
            new NameToken("Hai", "海", "하이"),
            new NameToken("Shan", "山", "산"),
            new NameToken("Song", "松", "쑹"),
            new NameToken("Qing", "青", "칭"),
            new NameToken("Bai", "白", "바이"),
            new NameToken("Xing", "星", "싱"),
            new NameToken("He", "河", "허"),
            new NameToken("Qiu", "秋", "추"),
            new NameToken("Dong", "冬", "둥"),
            new NameToken("Chen", "晨", "천"),
            new NameToken("Xi", "曦", "시"),
            new NameToken("Yang", "阳", "양"),
            new NameToken("Yue", "岳", "웨"),
            new NameToken("Cheng", "城", "청"),
            new NameToken("Zhou", "舟", "저우"),
            new NameToken("Lan", "岚", "란"),
            new NameToken("Jiang", "江", "장"),
            new NameToken("Lan", "澜", "란"),
            new NameToken("Yue", "月", "웨"),
            new NameToken("Shuang", "霜", "솽"),
            new NameToken("Xue", "雪", "쉐"),
            new NameToken("Yu", "雨", "위"),
            new NameToken("Lu", "露", "루"),
            new NameToken("Hong", "虹", "훙"),
            new NameToken("Yun", "云", "윈"),
            new NameToken("Yan", "雁", "옌"),
            new NameToken("He", "鹤", "허"),
            new NameToken("Lu", "鹿", "루"),
            new NameToken("Ye", "野", "예"),
            new NameToken("Yuan", "原", "위안"),
            new NameToken("Gu", "谷", "구"),
            new NameToken("Mai", "麦", "마이"),
            new NameToken("Dao", "稻", "다오"),
            new NameToken("He", "禾", "허"),
            new NameToken("Cha", "茶", "차"),
            new NameToken("Zhu", "竹", "주"),
            new NameToken("Ya", "芽", "야"),
            new NameToken("Qin", "琴", "친"),
            new NameToken("Shu", "书", "수"),
            new NameToken("Hua", "画", "화"),
            new NameToken("Mo", "墨", "모"),
            new NameToken("Ge", "歌", "거"),
            new NameToken("Yan", "言", "옌"),
            new NameToken("Yu", "语", "위"),
            new NameToken("Zhi", "知", "즈"),
            new NameToken("Xing", "行", "싱"),
            new NameToken("Wang", "望", "왕"),
            new NameToken("Shou", "守", "서우"),
            new NameToken("Xin", "信", "신"),
            new NameToken("Yi", "义", "이"),
            new NameToken("Yong", "勇", "융"),
            new NameToken("Feng", "锋", "펑"),
            new NameToken("Tie", "铁", "톄"),
            new NameToken("Gang", "钢", "강"),
            new NameToken("Mingchuan", "明川", "밍촨"),
            new NameToken("Yuanshan", "远山", "위안산"),
            new NameToken("Anping", "安平", "안핑"),
            new NameToken("Qinghe", "青禾", "칭허"),
            new NameToken("Xingye", "星野", "싱예"),
            new NameToken("Nanfeng", "南风", "난펑"),
            new NameToken("Beichen", "北辰", "베이천"),
            new NameToken("Yunzhou", "云舟", "윈저우"),
            new NameToken("Changhe", "长河", "창허"),
            new NameToken("Jingming", "景明", "징밍"),
            new NameToken("Jiangyue", "江月", "장웨"),
            new NameToken("Linshen", "林深", "린선"),
            new NameToken("Songnian", "松年", "쑹녠"),
            new NameToken("Zhiqiu", "知秋", "즈추"),
            new NameToken("Yingxue", "映雪", "잉쉐"),
            new NameToken("Changfeng", "长风", "창펑"),
            new NameToken("Qinglan", "青岚", "칭란"),
            new NameToken("Yansong", "岩松", "옌쑹"),
            new NameToken("Lean", "乐安", "러안"),
            new NameToken("Shoucheng", "守成", "서우청"),
            new NameToken("Qiming", "启明", "치밍"),
            new NameToken("Wenyuan", "文远", "원위안"),
            new NameToken("Zimo", "子墨", "쯔모"),
            new NameToken("Yanchu", "言初", "옌추"),
            new NameToken("Nianan", "念安", "녠안"),
            new NameToken("Huaixin", "怀信", "화이신"),
            new NameToken("Zhiyuan", "志远", "즈위안"),
            new NameToken("Haoran", "浩然", "하오란"),
            new NameToken("Yifan", "一帆", "이판"),
            new NameToken("Jiamu", "嘉木", "자무"),
            new NameToken("Mingyue", "明月", "밍웨"),
            new NameToken("Yusheng", "雨生", "위성"),
            new NameToken("Wangshu", "望舒", "왕수"),
            new NameToken("Zhaoyang", "昭阳", "자오양"),
            new NameToken("Huaijin", "怀瑾", "화이진"),
            new NameToken("Xingzhou", "行舟", "싱저우"),
        };

        private static readonly NameToken[] WesternFirst =
        {
            new NameToken("Alex", "亚历克斯", "알렉스"),
            new NameToken("Avery", "埃弗里", "에이버리"),
            new NameToken("Blake", "布莱克", "블레이크"),
            new NameToken("Casey", "凯西", "케이시"),
            new NameToken("Charlie", "查理", "찰리"),
            new NameToken("Dakota", "达科塔", "다코타"),
            new NameToken("Drew", "德鲁", "드루"),
            new NameToken("Ellis", "埃利斯", "엘리스"),
            new NameToken("Emery", "埃默里", "에머리"),
            new NameToken("Finley", "芬利", "핀리"),
            new NameToken("Frankie", "弗兰基", "프랭키"),
            new NameToken("Harper", "哈珀", "하퍼"),
            new NameToken("Hayden", "海登", "헤이든"),
            new NameToken("Jamie", "杰米", "제이미"),
            new NameToken("Jordan", "乔丹", "조던"),
            new NameToken("Jules", "朱尔斯", "줄스"),
            new NameToken("Kai", "凯", "카이"),
            new NameToken("Kendall", "肯德尔", "켄들"),
            new NameToken("Lane", "莱恩", "레인"),
            new NameToken("Lee", "李", "리"),
            new NameToken("Logan", "洛根", "로건"),
            new NameToken("Morgan", "摩根", "모건"),
            new NameToken("Noel", "诺埃尔", "노엘"),
            new NameToken("Parker", "帕克", "파커"),
            new NameToken("Quinn", "奎因", "퀸"),
            new NameToken("Reese", "里斯", "리스"),
            new NameToken("Riley", "莱利", "라일리"),
            new NameToken("River", "里弗", "리버"),
            new NameToken("Robin", "罗宾", "로빈"),
            new NameToken("Rory", "罗里", "로리"),
            new NameToken("Rowan", "罗恩", "로언"),
            new NameToken("Sage", "塞奇", "세이지"),
            new NameToken("Sam", "萨姆", "샘"),
            new NameToken("Sasha", "萨沙", "사샤"),
            new NameToken("Shannon", "香农", "섀넌"),
            new NameToken("Sidney", "西德尼", "시드니"),
            new NameToken("Skyler", "斯凯勒", "스카일러"),
            new NameToken("Taylor", "泰勒", "테일러"),
            new NameToken("Terry", "特里", "테리"),
            new NameToken("Theo", "西奥", "테오"),
            new NameToken("Toby", "托比", "토비"),
            new NameToken("Wren", "雷恩", "렌"),
            new NameToken("Adrian", "阿德里安", "에이드리언"),
            new NameToken("Aiden", "艾登", "에이든"),
            new NameToken("Alan", "艾伦", "앨런"),
            new NameToken("Archer", "阿彻", "아처"),
            new NameToken("Arthur", "亚瑟", "아서"),
            new NameToken("Ashton", "阿什顿", "애슈턴"),
            new NameToken("Austin", "奥斯汀", "오스틴"),
            new NameToken("Bailey", "贝利", "베일리"),
            new NameToken("Cameron", "卡梅伦", "캐머런"),
            new NameToken("Carson", "卡森", "카슨"),
            new NameToken("Carter", "卡特", "카터"),
            new NameToken("Cole", "科尔", "콜"),
            new NameToken("Dallas", "达拉斯", "댈러스"),
            new NameToken("Daniel", "丹尼尔", "대니얼"),
            new NameToken("Darcy", "达西", "다르시"),
            new NameToken("Dylan", "迪伦", "딜런"),
            new NameToken("Elliott", "埃利奥特", "엘리엇"),
            new NameToken("Evan", "埃文", "에번"),
            new NameToken("Felix", "费利克斯", "펠릭스"),
            new NameToken("Francis", "弗朗西斯", "프랜시스"),
            new NameToken("Gabriel", "加布里埃尔", "가브리엘"),
            new NameToken("Gray", "格雷", "그레이"),
            new NameToken("Henry", "亨利", "헨리"),
            new NameToken("Hunter", "亨特", "헌터"),
            new NameToken("Isaac", "艾萨克", "아이작"),
            new NameToken("Jasper", "贾斯珀", "재스퍼"),
            new NameToken("Jesse", "杰西", "제시"),
            new NameToken("Jude", "裘德", "주드"),
            new NameToken("Julian", "朱利安", "줄리언"),
            new NameToken("Luca", "卢卡", "루카"),
            new NameToken("Mason", "梅森", "메이슨"),
            new NameToken("Micah", "迈卡", "마이카"),
            new NameToken("Miles", "迈尔斯", "마일스"),
            new NameToken("Milo", "迈洛", "마일로"),
            new NameToken("Nolan", "诺兰", "놀런"),
            new NameToken("Owen", "欧文", "오언"),
            new NameToken("Phoenix", "菲尼克斯", "피닉스"),
            new NameToken("Remy", "雷米", "레미"),
            new NameToken("Ryan", "瑞安", "라이언"),
            new NameToken("Sawyer", "索耶", "소여"),
            new NameToken("Spencer", "斯宾塞", "스펜서"),
            new NameToken("Wesley", "韦斯利", "웨슬리"),
            new NameToken("Wyatt", "怀亚特", "와이엇"),
        };

        private static readonly NameToken[] WesternLast =
        {
            new NameToken("Adams", "亚当斯", "애덤스"),
            new NameToken("Allen", "艾伦", "앨런"),
            new NameToken("Archer", "阿彻", "아처"),
            new NameToken("Ash", "阿什", "애시"),
            new NameToken("Baker", "贝克", "베이커"),
            new NameToken("Banks", "班克斯", "뱅크스"),
            new NameToken("Bell", "贝尔", "벨"),
            new NameToken("Bennett", "贝内特", "베넷"),
            new NameToken("Bishop", "比肖普", "비숍"),
            new NameToken("Blake", "布莱克", "블레이크"),
            new NameToken("Brooks", "布鲁克斯", "브룩스"),
            new NameToken("Brown", "布朗", "브라운"),
            new NameToken("Carter", "卡特", "카터"),
            new NameToken("Clarke", "克拉克", "클라크"),
            new NameToken("Cole", "科尔", "콜"),
            new NameToken("Collins", "柯林斯", "콜린스"),
            new NameToken("Cooper", "库珀", "쿠퍼"),
            new NameToken("Cross", "克罗斯", "크로스"),
            new NameToken("Dale", "戴尔", "데일"),
            new NameToken("Dawson", "道森", "도슨"),
            new NameToken("Dean", "迪恩", "딘"),
            new NameToken("Drake", "德雷克", "드레이크"),
            new NameToken("Ellis", "埃利斯", "엘리스"),
            new NameToken("Evans", "埃文斯", "에번스"),
            new NameToken("Finch", "芬奇", "핀치"),
            new NameToken("Fisher", "费舍尔", "피셔"),
            new NameToken("Flint", "弗林特", "플린트"),
            new NameToken("Ford", "福特", "포드"),
            new NameToken("Foster", "福斯特", "포스터"),
            new NameToken("Fox", "福克斯", "폭스"),
            new NameToken("Frost", "弗罗斯特", "프로스트"),
            new NameToken("Gray", "格雷", "그레이"),
            new NameToken("Green", "格林", "그린"),
            new NameToken("Hale", "黑尔", "헤일"),
            new NameToken("Hall", "霍尔", "홀"),
            new NameToken("Harris", "哈里斯", "해리스"),
            new NameToken("Hart", "哈特", "하트"),
            new NameToken("Hayes", "海斯", "헤이스"),
            new NameToken("Hill", "希尔", "힐"),
            new NameToken("Hunter", "亨特", "헌터"),
            new NameToken("Jones", "琼斯", "존스"),
            new NameToken("King", "金", "킹"),
            new NameToken("Knight", "奈特", "나이트"),
            new NameToken("Lake", "莱克", "레이크"),
            new NameToken("Lane", "莱恩", "레인"),
            new NameToken("Lee", "李", "리"),
            new NameToken("Lewis", "刘易斯", "루이스"),
            new NameToken("Long", "朗", "롱"),
            new NameToken("Marsh", "马什", "마시"),
            new NameToken("Mason", "梅森", "메이슨"),
            new NameToken("Miller", "米勒", "밀러"),
            new NameToken("Moore", "摩尔", "무어"),
            new NameToken("Morgan", "摩根", "모건"),
            new NameToken("Nash", "纳什", "내시"),
            new NameToken("North", "诺斯", "노스"),
            new NameToken("Oak", "奥克", "오크"),
            new NameToken("Palmer", "帕尔默", "파머"),
            new NameToken("Parker", "帕克", "파커"),
            new NameToken("Perry", "佩里", "페리"),
            new NameToken("Pike", "派克", "파이크"),
            new NameToken("Price", "普赖斯", "프라이스"),
            new NameToken("Quinn", "奎因", "퀸"),
            new NameToken("Reed", "里德", "리드"),
            new NameToken("Rhodes", "罗兹", "로즈"),
            new NameToken("Rivers", "里弗斯", "리버스"),
            new NameToken("Rose", "罗斯", "로즈"),
            new NameToken("Rowan", "罗恩", "로언"),
            new NameToken("Shaw", "肖", "쇼"),
            new NameToken("Stone", "斯通", "스톤"),
            new NameToken("Swift", "斯威夫特", "스위프트"),
            new NameToken("Taylor", "泰勒", "테일러"),
            new NameToken("Thorn", "索恩", "손"),
            new NameToken("Vale", "韦尔", "베일"),
            new NameToken("Walker", "沃克", "워커"),
            new NameToken("Ward", "沃德", "워드"),
            new NameToken("Warren", "沃伦", "워런"),
            new NameToken("Wells", "韦尔斯", "웰스"),
            new NameToken("West", "韦斯特", "웨스트"),
            new NameToken("White", "怀特", "화이트"),
            new NameToken("Wilder", "怀尔德", "와일더"),
            new NameToken("Williams", "威廉姆斯", "윌리엄스"),
            new NameToken("Winter", "温特", "윈터"),
            new NameToken("Wolf", "沃尔夫", "울프"),
            new NameToken("Wood", "伍德", "우드"),
            new NameToken("Woods", "伍兹", "우즈"),
            new NameToken("Wright", "赖特", "라이트"),
            new NameToken("Young", "扬", "영"),
        };

        private static readonly string[] SourceReaders =
        {
            "Yexiaoyang.InteriorExpansion.DistrictBattleResultPresentation|Lines",
            "Yexiaoyang.InteriorExpansion.DistrictBattleView|ReserveSide",
            "Yexiaoyang.InteriorExpansion.DistrictBattleView|Side",
            "Yexiaoyang.InteriorExpansion.DistrictMapVisuals|Assignments",
            "Yexiaoyang.InteriorExpansion.DistrictMapVisuals+<>c|<Assignments>b__2_8",
            "Yexiaoyang.InteriorExpansion.DistrictService|CommitPermanentDeaths",
            "Yexiaoyang.InteriorExpansion.DistrictService|CompleteWingedMarketReturn",
            "Yexiaoyang.InteriorExpansion.DistrictService|CreateRosterFighter",
            "Yexiaoyang.InteriorExpansion.DistrictService|CreateTacticalTest",
            "Yexiaoyang.InteriorExpansion.DistrictService|EnsureBattleHydrated",
            "Yexiaoyang.InteriorExpansion.DistrictService|GrantExperience",
            "Yexiaoyang.InteriorExpansion.DistrictService+<>c|<ReportReturn>b__200_0",
            "Yexiaoyang.InteriorExpansion.DistrictService+<>c|<StartBattle>b__62_4",
            "Yexiaoyang.InteriorExpansion.DistrictUI|AddAssignmentTooltip",
            "Yexiaoyang.InteriorExpansion.FactoryFirstVisit|Queue",
            "Yexiaoyang.InteriorExpansion.MechCombat|EquipGuard",
            "Yexiaoyang.InteriorExpansion.RoomPanels|DrawChief",
            "Yexiaoyang.InteriorExpansion.RoomPanels|DrawRankRow",
            "Yexiaoyang.InteriorExpansion.RoomPanels|ShowDistrictAssignment",
            "Yexiaoyang.InteriorExpansion.RoomPanels+<>c|<ShowRankPicker>b__69_5",
            "Yexiaoyang.InteriorExpansion.RoomPanels+<>c__DisplayClass69_0|<ShowRankPicker>g__Filter|3",
            "Yexiaoyang.InteriorExpansion.SoldierMissionTraits|Blocked",
            "Yexiaoyang.InteriorExpansion.SoldierProgression|Describe",
            "Yexiaoyang.InteriorExpansion.SoldierService|ApplyNuonuoAction",
            "Yexiaoyang.InteriorExpansion.SoldierService|OpenMechInventory",
            "Yexiaoyang.InteriorExpansion.SoldierWindows|DrawRosterEntries",
            "Yexiaoyang.InteriorExpansion.SoldierWindows+RecruitPanel|Build",
            "Yexiaoyang.InteriorExpansion.SoldierWindows+RosterPanel|AskDismantle",
            "Yexiaoyang.InteriorExpansion.SoldierWindows+RosterPanel|OpenProfessionDecision",
            "Yexiaoyang.InteriorExpansion.SoldierWindows+RosterPanel|OpenTraitDecision",
            "Yexiaoyang.InteriorExpansion.TacticalBattleBriefing|BuildTeam",
            "Yexiaoyang.InteriorExpansion.TacticalBattleJournal|Name",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|BattleUnitName",
        };

        private static readonly string[] CompositionReaders =
        {
            "Yexiaoyang.InteriorExpansion.SoldierTraitStrip|Tooltip",
            "Yexiaoyang.InteriorExpansion.DistrictUI+<>c__DisplayClass47_0|<AddAssignmentTooltip>b__0",
            "Yexiaoyang.InteriorExpansion.CommandNightReports|Add",
            "Yexiaoyang.InteriorExpansion.DistrictBattleResultPresentation|Lines",
            "Yexiaoyang.InteriorExpansion.DistrictBattleView|EquipmentStrip",
            "Yexiaoyang.InteriorExpansion.DistrictBattleView|ReserveSide",
            "Yexiaoyang.InteriorExpansion.DistrictBattleView|Side",
            "Yexiaoyang.InteriorExpansion.DistrictBattleView|SpawnPop",
            "Yexiaoyang.InteriorExpansion.DistrictBattleView|Update",
            "Yexiaoyang.InteriorExpansion.DistrictMapVisuals|Assignments",
            "Yexiaoyang.InteriorExpansion.DistrictMapVisuals+<>c|<Assignments>b__2_8",
            "Yexiaoyang.InteriorExpansion.DistrictService|CommitPermanentDeaths",
            "Yexiaoyang.InteriorExpansion.DistrictService|CompleteWingedMarketReturn",
            "Yexiaoyang.InteriorExpansion.DistrictService|CreateRosterFighter",
            "Yexiaoyang.InteriorExpansion.DistrictService|CreateTacticalTest",
            "Yexiaoyang.InteriorExpansion.DistrictService|EnsureBattleHydrated",
            "Yexiaoyang.InteriorExpansion.DistrictService|Format",
            "Yexiaoyang.InteriorExpansion.DistrictService|GrantExperience",
            "Yexiaoyang.InteriorExpansion.DistrictService|ReportReturn",
            "Yexiaoyang.InteriorExpansion.DistrictService+<>c|<ReportReturn>b__200_0",
            "Yexiaoyang.InteriorExpansion.DistrictService+<>c|<StartBattle>b__62_4",
            "Yexiaoyang.InteriorExpansion.DistrictUI|AddAssignmentTooltip",
            "Yexiaoyang.InteriorExpansion.DistrictUI|F",
            "Yexiaoyang.InteriorExpansion.FactoryFirstVisit|IntroductionLines",
            "Yexiaoyang.InteriorExpansion.FactoryFirstVisit|Queue",
            "Yexiaoyang.InteriorExpansion.FactoryFirstVisit|Text",
            "Yexiaoyang.InteriorExpansion.MechCombat|EquipGuard",
            "Yexiaoyang.InteriorExpansion.RoomPanels|DrawChief",
            "Yexiaoyang.InteriorExpansion.RoomPanels|DrawRankRow",
            "Yexiaoyang.InteriorExpansion.RoomPanels|ShowDistrictAssignment",
            "Yexiaoyang.InteriorExpansion.RoomPanels+<>c|<ShowRankPicker>b__69_5",
            "Yexiaoyang.InteriorExpansion.RoomPanels+<>c__DisplayClass69_0|<ShowRankPicker>g__Filter|3",
            "Yexiaoyang.InteriorExpansion.SoldierMissionTraits|Blocked",
            "Yexiaoyang.InteriorExpansion.SoldierProgression|Describe",
            "Yexiaoyang.InteriorExpansion.SoldierService|ApplyNuonuoAction",
            "Yexiaoyang.InteriorExpansion.SoldierService|OpenMechInventory",
            "Yexiaoyang.InteriorExpansion.SoldierWindows|DrawRosterEntries",
            "Yexiaoyang.InteriorExpansion.SoldierWindows|F",
            "Yexiaoyang.InteriorExpansion.SoldierWindows+RecruitPanel|Build",
            "Yexiaoyang.InteriorExpansion.SoldierWindows+RosterPanel|AskDismantle",
            "Yexiaoyang.InteriorExpansion.SoldierWindows+RosterPanel|OpenProfessionDecision",
            "Yexiaoyang.InteriorExpansion.SoldierWindows+RosterPanel|OpenTraitDecision",
            "Yexiaoyang.InteriorExpansion.TacticalBattleBriefing|BuildTeam",
            "Yexiaoyang.InteriorExpansion.TacticalBattleBriefing|Format",
            "Yexiaoyang.InteriorExpansion.TacticalBattleJournal|Name",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|<BuildPersonalSkillButton>b__109_2",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|<BuildSupportSkillButton>b__111_2",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|BattleUnitName",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|Format",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|Impact",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|LogLine",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|LogText",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|PersonalText",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|ProfessionText",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|ReagentOutcome",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|RefreshCardReagentStatus",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|RefreshLog",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|RefreshUnitCard",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|ShowProfessionDamage",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|SkillTooltip",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|Text",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|UnitTooltip",
            "Yexiaoyang.InteriorExpansion.TacticalBattleView|VeteranTooltip",
        };
    }
}
