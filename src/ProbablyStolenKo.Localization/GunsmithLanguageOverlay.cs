using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace ProbablyStolenKo
{
    // All persistent text remains the author's text. Only the two paper TMP sinks and owned
    // developer UI elements are projected; neither a tag nor a commission/gallery save is edited.
    internal sealed class GunsmithLanguageOverlay
    {
        internal const string TargetModId = "gunsmith_expansion";
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        private Harmony _harmony;
        private static LoadedMod _loaded;
        private static readonly List<Template> Templates = new List<Template>();
        private static readonly Dictionary<string, WindowBinding> Windows = new Dictionary<string, WindowBinding>(StringComparer.Ordinal);
        private static readonly List<OrderBinding> Orders = new List<OrderBinding>();
        private static FieldInfo _columnName, _columnButtons, _buttonName, _buttonTip;
        private static FieldInfo _typewriter;
        private static Func<TextBubble, bool> _isShowing;
        private static Action<TextBubble, string> _setCompletedText;
        private static FieldInfo _showedEvent, _startedEvent, _disappearedEvent;
        private static Func<object> _devColumns, _neonColumns;
        private static WeakReference<CompletionRestore> _completionRestore;
        private static CompletionRestore OwnedCompletion => _completionRestore != null &&
            _completionRestore.TryGetTarget(out var completion) ? completion : null;
        private static bool _pendingDialogue;
        private static string _dialogueLast;
        private static GameItem _paperItem;
        private static PaperUIManager _paper;
        private static string _paperTitle, _paperBody, _locale;
        private static bool _refreshing;

        internal void Apply(LoadedMod loaded)
        {
            if (_harmony != null) return;
            if (loaded == null || loaded.Manifest == null || loaded.Manifest.ID != TargetModId)
                throw new ArgumentException("Gunsmith overlay requires its owning mod.", nameof(loaded));
            var assembly = loaded.Assembly ?? throw new ArgumentException("Gunsmith assembly is not loaded.", nameof(loaded));
            var dev = assembly.GetType("GunsmithExpansion.DevWindow", true);
            var menu = assembly.GetType("GunsmithExpansion.DevMenu", true);
            var neon = assembly.GetType("GunsmithExpansion.NeonDevMenu", true);
            var commission = assembly.GetType("GunsmithExpansion.Commission", true);
            var button = dev.GetNestedType("Button", BindingFlags.Public | BindingFlags.NonPublic);
            var columns = menu.GetMethod("Columns", All);
            var tuple = columns.ReturnType.GetGenericArguments()[0];
            var harmony = new Harmony("probably-stolen-ko-localization.gunsmith-language");
            try
            {
                _loaded = loaded;
                _columnName = tuple.GetField("Item1");
                _columnButtons = tuple.GetField("Item2");
                _buttonName = button.GetField("name", All);
                _buttonTip = button.GetField("tip", All);
                if (_columnName == null || _columnButtons == null || _buttonName == null || _buttonTip == null)
                    throw new MissingFieldException("Unsupported Gunsmith developer column contract.");
                AddOwnedTemplates();
                _typewriter = typeof(TextBubble).GetField("typewriter");
                var showing = _typewriter.FieldType.GetProperty("isShowingText");
                if (showing == null) throw new MissingMemberException("TextBubble typewriter isShowingText");
                var bubble = Expression.Parameter(typeof(TextBubble), "bubble");
                _isShowing = Expression.Lambda<Func<TextBubble, bool>>(
                    Expression.Property(Expression.Field(bubble, _typewriter), showing), bubble).Compile();
                var animator = Expression.Property(Expression.Field(bubble, _typewriter), _typewriter.FieldType.GetProperty("TextAnimator", All));
                var rendered = Expression.Parameter(typeof(string), "rendered");
                _setCompletedText = Expression.Lambda<Action<TextBubble, string>>(
                    Expression.Call(animator, animator.Type.GetMethod("SetText", new[] { typeof(string) }), rendered), bubble, rendered).Compile();
                _showedEvent = _typewriter.FieldType.GetField("onTextShowed");
                _startedEvent = _typewriter.FieldType.GetField("onTypewriterStart");
                _disappearedEvent = _typewriter.FieldType.GetField("onTextDisappeared");
                if (_showedEvent == null || _startedEvent == null || _disappearedEvent == null)
                    throw new MissingMemberException("TextBubble typewriter completion/start/disappearance events");
                _devColumns = (Func<object>)Delegate.CreateDelegate(typeof(Func<object>), columns);
                _neonColumns = (Func<object>)Delegate.CreateDelegate(typeof(Func<object>), neon.GetMethod("Columns", All));
                AddNativeTemplates();
                Patch(harmony, menu.GetMethod("Report", All, null, new[] { typeof(string), typeof(int), typeof(int), typeof(List<string>) }, null), "ReportTranspiler", true);
                Patch(harmony, dev.GetMethod("Open", All), "AfterDevOpen");
                Patch(harmony, commission.GetMethod("StoredOrder", All, null, Type.EmptyTypes, null), "AfterStoredOrder");
                Patch(harmony, ModReflect.Target(typeof(PaperUIManager), "OpenGeneralSlipUI", new[] { typeof(GameItem) }), "AfterPaperOpen");
                Patch(harmony, ModReflect.Target(typeof(PaperUIManager), "CloseGeneralSlipUI", Type.EmptyTypes), "AfterPaperClose");
                Patch(harmony, ModReflect.Target(typeof(DialogUIManager), "DisplayClientText", new[] { typeof(Dialogue) }), "DialogueTranspiler", true);
                Patch(harmony, ModReflect.Target(typeof(NetworkUpgrade), "GetLocalizedSubtitle", new[] { typeof(string), typeof(Func<string>) }), "AfterCategory");
                Patch(harmony, ModReflect.Target(typeof(NetworkUpgrade), "GetTabLabel", new[] { typeof(string) }), "AfterTab");
                _harmony = harmony;
                OwnedCompletion?.Cancel();
            }
            catch
            {
                try { harmony.UnpatchAll(harmony.Id); }
                finally { Clear(); }
                throw;
            }
        }

        internal void Restore()
        {
            if (_harmony == null) return;
            try
            {
                if (_harmony != null) _harmony.UnpatchAll(_harmony.Id);
                // Parent has already restored managed routes and original native dictionaries.
                foreach (var binding in Windows.Values) binding.Restore();
                foreach (var order in Orders) order.Refresh(true);
                RestoreDialogue();
                if (_paper != null && _paperItem != null)
                {
                    SetOwned(_paper.generalSlipTitle, _paperTitle, _paperItem.GetTagReadonly("SLIP_TITLE").GetString());
                    SetOwned(_paper.generalSlipBody, _paperBody, _paperItem.GetTagReadonly("SLIP_BODY").GetString());
                }
            }
            finally { _harmony = null; Clear(); }
        }

        private static void Clear()
        {
            _loaded = null;
            Templates.Clear(); Windows.Clear(); Orders.Clear();
            _columnName = _columnButtons = _buttonName = _buttonTip = null;
            _typewriter = _showedEvent = _startedEvent = _disappearedEvent = null;
            _isShowing = null; _setCompletedText = null; _devColumns = _neonColumns = null;
            _dialogueLast = null; _pendingDialogue = false;
            _paperItem = null; _paper = null; _paperTitle = _paperBody = _locale = null;
            _refreshing = false;
        }

        private static void Patch(Harmony harmony, MethodBase method, string hook, bool transpiler = false)
        {
            if (method == null) throw new MissingMethodException("Gunsmith display hook: " + hook);
            var patch = new HarmonyMethod(typeof(GunsmithLanguageOverlay), hook);
            if (transpiler) harmony.Patch(method, transpiler: patch);
            else harmony.Patch(method, postfix: patch);
        }

        private static bool Korean => (LocHelper.GetCurrentLocaleCode() ?? "").StartsWith("ko", StringComparison.OrdinalIgnoreCase);

        private static IEnumerable<CodeInstruction> ReportTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var concat = typeof(string).GetMethod("Concat", new[] { typeof(string[]) });
            var format = typeof(GunsmithLanguageOverlay).GetMethod(nameof(ReportSentence), All);
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(concat)) { instruction.opcode = OpCodes.Call; instruction.operand = format; }
                yield return instruction;
            }
        }

        // The array at Report IL171..237 is [prefix, missing, of, made, space, what, suffix].
        // Keep the logger's different seven-element array untouched and retain the original UI action.
        private static string ReportSentence(string[] parts)
        {
            if (!Korean || parts == null || parts.Length != 7 || parts[0] != "Gunsmith: " ||
                parts[2] != " of " || parts[6] != " did not fit and were not spawned. Free some space in the store.")
                return string.Concat(parts);
            return "총기 제작자: " + parts[5] + " 총 " + parts[3] + "개 중 " + parts[1] +
                "개는 놓을 공간이 없어 생성하지 않았습니다. 가게의 공간을 비우세요.";
        }

        // These hooks change returned labels only. NetworkUpgrade.subtitle/tab, definitions,
        // filter keys and dropdown indices retain their exact producer identities ("Gunsmith").
        private static void AfterCategory(string __0, Func<string> __1, ref string __result)
        {
            if (__0 == "Gunsmith" && __1 == null && Korean) __result = LocHelper.GetLocalizedNewGame("gunsmith");
        }
        private static void AfterTab(string __0, ref string __result)
        {
            if (__0 == "Gunsmith" && Korean) __result = LocHelper.GetLocalizedNewGame("gunsmith");
        }

        // Called by the shared bridge update only after native CSV and managed routes are ready.
        internal void Refresh(string locale)
        {
            if (_refreshing || _loaded == null) return;
            if (_locale == locale) { if (_pendingDialogue) RefreshDialogue(); return; }
            _refreshing = true;
            try
            {
                _locale = locale;
                AddOwnedTemplates();
                foreach (var template in Templates) template.Add(template.Current());
                CaptureExistingWindows();
                foreach (var binding in Windows.Values) binding.Refresh(locale);
                for (var i = Orders.Count - 1; i >= 0; i--) if (!Orders[i].Refresh(false)) Orders.RemoveAt(i);
                if (_paper != null && _paperItem != null && _paper.generalSlipPanel != null && _paper.generalSlipPanel.activeSelf)
                    ProjectPaper(_paper, _paperItem);
                RefreshDialogue();
            }
            finally { _refreshing = false; }
        }

        private static void CaptureExistingWindows()
        {
            var manager = CustomUIManager.Instance;
            if (manager == null) return;
            foreach (var id in new[] { "gsx_dev_panel", "gsx_neon_dev_panel" })
            {
                var window = manager.GetWindow(id);
                if (window == null || !window.IsAlive || (Windows.TryGetValue(id, out var cached) && ReferenceEquals(cached.Window, window))) continue;
                Windows[id] = new WindowBinding(window, id == "gsx_dev_panel" ? _devColumns : _neonColumns);
            }
        }

        private static void AfterDevOpen(string __0, string __1, Delegate __2)
        {
            if (__0 != "gsx_dev_panel" && __0 != "gsx_neon_dev_panel") return;
            var manager = CustomUIManager.Instance;
            var window = manager == null ? null : manager.GetWindow(__0);
            if (window == null || !window.IsAlive) return;
            if (!Windows.TryGetValue(__0, out var binding) || !ReferenceEquals(binding.Window, window))
            {
                binding = new WindowBinding(window, (Func<object>)__2);
                Windows[__0] = binding;
            }
            binding.Refresh(LocHelper.GetCurrentLocaleCode());
        }

        private sealed class WindowBinding
        {
            internal readonly CustomUIWindow Window;
            private readonly Func<object> _columns;
            private readonly List<ElementBinding> _elements = new List<ElementBinding>();
            private string _lastTitle;
            private string _renderedLocale;
            internal WindowBinding(CustomUIWindow window, Func<object> columns)
            {
                Window = window; _columns = columns;
                _lastTitle = window.frame == null || window.frame.titleText == null ? null : window.frame.titleText.text;
                // Open's actual construction uses only anonymous label/button element roots.
                // Bind existing roots too: this covers English windows alive before Apply.
                // Never recreate a window, touch actions, or enumerate/write input values.
                if (window.ContentRoot != null)
                    foreach (var transform in window.ContentRoot.GetComponentsInChildren<Transform>(true))
                        if (transform.name == "label" || transform.name == "button")
                        {
                            var element = CustomUIElement.Bind(transform.gameObject, null);
                            if (element.text != null) _elements.Add(new ElementBinding(element, transform.name == "label"));
                        }
            }
            internal void Refresh(string locale, bool canonical = false)
            {
                if (!Window.IsAlive || (!canonical && _renderedLocale == locale)) return;
                var values = new List<DisplayValue>();
                foreach (var column in (IEnumerable)_columns())
                {
                    values.Add(new DisplayValue("<b>" + (string)_columnName.GetValue(column) + "</b>", null, true));
                    foreach (var button in (Array)_columnButtons.GetValue(column))
                        values.Add(new DisplayValue((string)_buttonName.GetValue(button), (string)_buttonTip.GetValue(button), false));
                }
                // A different mod may have changed the layout. Never reassign text to a wrong
                // control when structural correspondence is no longer proved.
                if (values.Count != _elements.Count) return;
                if (Window.frame != null && Window.frame.titleText != null && Window.frame.titleText.text == _lastTitle)
                {
                    var english = Window.id == "gsx_dev_panel" ? "Vanilla Overhaul - Gunsmith (dev)" : "Neon Undertow (Gunsmith dev)";
                    var korean = Window.id == "gsx_dev_panel" ? "Vanilla Overhaul - Gunsmith (개발)" : "Neon Undertow (Gunsmith 개발)";
                    if (_lastTitle == english || _lastTitle == korean)
                    { _lastTitle = !canonical && Korean ? korean : english; Window.SetTitle(_lastTitle); }
                }
                for (var i = 0; i < values.Count; i++) if (values[i].Header != _elements[i].Header) return;
                for (var i = 0; i < values.Count; i++) _elements[i].Set(values[i]);
                _renderedLocale = locale;
            }
            internal void Restore() => Refresh(LocHelper.GetCurrentLocaleCode(), true);
        }
        private sealed class DisplayValue
        {
            internal readonly string Text, Tip; internal readonly bool Header;
            internal DisplayValue(string text, string tip, bool header) { Text = text; Tip = tip; Header = header; }
        }
        private sealed class ElementBinding
        {
            private readonly CustomUIElement _element;
            private readonly CustomUITooltipTrigger _tooltip;
            private string _lastTip;
            private string _last;
            internal readonly bool Header;
            internal ElementBinding(CustomUIElement element, bool header)
            {
                _element = element; Header = header; _last = element.text.text;
                _tooltip = element.root.GetComponent<CustomUITooltipTrigger>();
                _lastTip = _tooltip == null ? null : _tooltip.tooltipText;
            }
            internal void Set(DisplayValue value)
            {
                if (!_element.IsAlive || _element.text == null || _element.text.text != _last) return;
                _element.SetText(value.Text);
                if (_tooltip != null && _tooltip.tooltipText == _lastTip)
                    _tooltip.tooltipText = _lastTip = value.Tip ?? "";
                _last = value.Text;
            }
        }

        private static bool CommissionClient()
        {
            var store = PlayerStore.Instance;
            var client = store == null || store.currentClientInstance == null ? null : store.currentClientInstance.GetClientBlueprint();
            var id = client == null ? null : client.identifier;
            return id == "gunsmith_expansion.commission" ||
                id == "gunsmith_expansion.gun_buyer_1_commission" || id == "gunsmith_expansion.gun_buyer_2_commission" ||
                id == "gunsmith_expansion.gun_buyer_3_commission" || id == "gunsmith_expansion.shady_buyer_1_commission" ||
                id == "gunsmith_expansion.shady_buyer_2_commission" || id == "gunsmith_expansion.shady_buyer_3_commission";
        }
        private static string DialogueText(Dialogue dialogue)
        {
            var raw = dialogue == null ? null : dialogue.plainText;
            if (!CommissionClient()) return raw;
            return _dialogueLast = ProjectDialogue(raw);
        }
        private static IEnumerable<CodeInstruction> DialogueTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var text = typeof(Dialogue).GetField("plainText");
            var project = typeof(GunsmithLanguageOverlay).GetMethod(nameof(DialogueText), All);
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, text))
                { instruction.opcode = OpCodes.Call; instruction.operand = project; }
                yield return instruction;
            }
        }
        private static void RefreshDialogue()
        {
            _pendingDialogue = false;
            var ui = DialogUIManager.Instance;
            if (ui == null || !CommissionClient() || ui.currentDialog == null || ui.clientBubble == null ||
                ui.clientBubble.textfield == null || !ui.clientBubble.gameObject.activeInHierarchy) return;
            // Do not cancel/replay typing actions or onTextShowed. After native typing finishes,
            // the shared ready-update callback replaces the completed owned bubble exactly once.
            if (_isShowing(ui.clientBubble)) { _pendingDialogue = true; return; }
            var raw = ui.currentDialog.plainText;
            var projected = ProjectDialogue(raw);
            if (raw == projected && _dialogueLast == null) return;
            var shown = ui.clientBubble.textfield.text;
            if (shown != raw && shown != _dialogueLast) return;
            _setCompletedText(ui.clientBubble, projected);
            _dialogueLast = projected;
        }

        private static void RestoreDialogue()
        {
            OwnedCompletion?.Cancel();
            var ui = DialogUIManager.Instance;
            if (ui == null || !CommissionClient() || ui.currentDialog == null || ui.clientBubble == null ||
                ui.clientBubble.textfield == null || !ui.clientBubble.gameObject.activeInHierarchy) return;
            if (!_isShowing(ui.clientBubble)) { RefreshDialogue(); return; }
            var raw = ui.currentDialog.plainText;
            var canonical = ProjectDialogue(raw);
            var expected = _dialogueLast ?? raw;
            if (canonical == expected) return;
            var writer = _typewriter.GetValue(ui.clientBubble);
            _completionRestore = new WeakReference<CompletionRestore>(new CompletionRestore(ui, ui.currentDialog, ui.clientBubble, raw, expected, canonical,
                (UnityEvent)_showedEvent.GetValue(writer), (UnityEvent)_startedEvent.GetValue(writer),
                (UnityEvent)_disappearedEvent.GetValue(writer), _setCompletedText));
        }

        // The ONLY state allowed to outlive Restore: a narrow one-shot listener with weak native
        // references, rendered strings and a native-only completed-text setter. No LoadedMod,
        // Gunsmith metadata/delegate, template, Harmony patch or frame host survives. Native
        // SetText(Shown) synchronizes animator/source without auto-restarting typing like TMP.text.
        private sealed class CompletionRestore
        {
            private WeakReference<DialogUIManager> _ui;
            private WeakReference<Dialogue> _dialogue;
            private WeakReference<TextBubble> _bubble;
            private WeakReference<UnityEvent> _showed, _started, _disappeared;
            private UnityAction _complete, _cancel;
            private Action<TextBubble, string> _setText;
            private string _raw, _expected, _canonical;
            internal CompletionRestore(DialogUIManager ui, Dialogue dialogue, TextBubble bubble,
                string raw, string expected, string canonical, UnityEvent showed, UnityEvent started, UnityEvent disappeared,
                Action<TextBubble, string> setText)
            {
                _ui = new WeakReference<DialogUIManager>(ui); _dialogue = new WeakReference<Dialogue>(dialogue);
                _bubble = new WeakReference<TextBubble>(bubble);
                _showed = new WeakReference<UnityEvent>(showed); _started = new WeakReference<UnityEvent>(started);
                _disappeared = new WeakReference<UnityEvent>(disappeared);
                _raw = raw; _expected = expected; _canonical = canonical;
                _complete = Complete; _cancel = Cancel;
                _setText = setText;
                showed.AddListener(_complete); started.AddListener(_cancel); disappeared.AddListener(_cancel);
            }
            private void Complete()
            {
                if (!ReferenceEquals(OwnedCompletion, this)) { Cancel(); return; }
                try
                {
                    if (_ui.TryGetTarget(out var ui) && ui != null && _dialogue.TryGetTarget(out var dialogue) &&
                        _bubble.TryGetTarget(out var bubble) && bubble != null &&
                        ReferenceEquals(DialogUIManager.Instance, ui) && ReferenceEquals(ui.currentDialog, dialogue) &&
                        ReferenceEquals(ui.clientBubble, bubble) && bubble.gameObject.activeInHierarchy && bubble.textfield != null &&
                        (bubble.textfield.text == _expected || bubble.textfield.text == _raw))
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
                if (ReferenceEquals(OwnedCompletion, this)) _completionRestore = null;
            }
        }

        private static void AfterStoredOrder(GunOrderData __result)
        {
            if (__result == null) return;
            var binding = new OrderBinding(__result);
            Orders.Add(binding);
            binding.Refresh(false);
        }

        private sealed class OrderBinding
        {
            private readonly WeakReference<GunOrderData> _order;
            private readonly string _original;
            private string _last;
            internal OrderBinding(GunOrderData order)
            { _order = new WeakReference<GunOrderData>(order); _original = _last = order.dialogText; }
            internal bool Refresh(bool restore)
            {
                if (!_order.TryGetTarget(out var order)) return false;
                if (order.dialogText == _last) order.dialogText = _last = restore ? _original : ProjectDialogue(_original);
                return true;
            }
        }
        private static void AfterPaperOpen(PaperUIManager __instance, GameItem __0)
        {
            _paper = __instance; _paperItem = __0;
            _paperTitle = __instance.generalSlipTitle == null ? null : __instance.generalSlipTitle.text;
            _paperBody = __instance.generalSlipBody == null ? null : __instance.generalSlipBody.text;
            ProjectPaper(__instance, __0);
        }
        private static void AfterPaperClose() { _paperItem = null; _paper = null; _paperTitle = _paperBody = null; }
        private static void SetOwned(TMP_Text sink, string previous, string value)
        { if (sink != null && sink.text == previous) sink.text = value; }

        private static void ProjectPaper(PaperUIManager paper, GameItem item)
        {
            if (item == null) return;
            var title = item.GetTagReadonly("SLIP_TITLE").GetString();
            var body = item.GetTagReadonly("SLIP_BODY").GetString();
            var projectedTitle = title; var projectedBody = body;
            switch (item.identifier)
            {
                case "gsx_faction_letter":
                    foreach (var faction in new[] { "rev", "sec", "bm" })
                        if (Recognized("arms_letter_title_" + faction, title) && Recognized("arms_letter_body_" + faction, body))
                        { projectedTitle = Current("arms_letter_title_" + faction); projectedBody = Current("arms_letter_body_" + faction); break; }
                    break;
                case "gsx_commission_slip":
                    if (Recognized("commission_slip_title", title) && ContainsBlock("commission_slip_required", body) && ContainsBlock("commission_slip_terms", body))
                    { projectedTitle = ProjectExact(title, "commission_slip_title"); projectedBody = ProjectCommission(body); }
                    break;
                case "gsx_patron_slip":
                    if (Recognized("patron_slip_title", title) &&
                        (ContainsBlock("patron_slip_circle", body) || ContainsBlock("patron_slip_done", body)) && ContainsBlock("patron_gallery_head", body))
                    { projectedTitle = Current("patron_slip_title"); projectedBody = ProjectPatron(body); }
                    break;
                default: return;
            }
            if (paper.generalSlipTitle != null && paper.generalSlipTitle.text == _paperTitle)
            { paper.generalSlipTitle.text = projectedTitle; _paperTitle = projectedTitle; }
            if (paper.generalSlipBody != null && paper.generalSlipBody.text == _paperBody)
            { paper.generalSlipBody.text = projectedBody; _paperBody = projectedBody; }
        }

        private static string ProjectCommission(string body)
        {
            // A captured custom gun name may itself contain blank lines. The actual required
            // section is the last authored header marker, not the first blank line in a name.
            var split = -1;
            foreach (var template in Templates)
                if (template.Key == "commission_slip_required")
                    foreach (var source in template.Sources)
                        split = Math.Max(split, body.LastIndexOf("\n\n" + source + "\n", StringComparison.Ordinal));
            if (split < 0) return body;
            var dialogue = ProjectDialogue(body.Substring(0, split));
            var rest = ProjectBlocks(body.Substring(split + 2), "commission_slip_");
            // Only source-proven requirement rows are interpreted. Unknown labels stay exact.
            var lines = rest.Split('\n');
            for (var i = 0; i < lines.Length; i++)
                if (lines[i].StartsWith("- ", StringComparison.Ordinal)) lines[i] = "- " + ProjectRequirement(lines[i].Substring(2));
            return dialogue + "\n\n" + string.Join("\n", lines);
        }

        private static string ProjectRequirement(string value)
        {
            foreach (var template in Templates)
            {
                if (template.Table == "Mechanic" && template.Key.StartsWith("mech_gun_", StringComparison.Ordinal))
                {
                    foreach (var source in template.Sources)
                    {
                        if (template.Key == "mech_gun_caliber" && value.StartsWith(source + ": ", StringComparison.Ordinal))
                        {
                            var caliber = value.Substring(source.Length + 2);
                            foreach (var name in Templates)
                                if (name.Table == "Mechanic" && name.Key.StartsWith("mech_caliber_", StringComparison.Ordinal))
                                    foreach (var old in name.Sources)
                                        if (caliber == old || caliber.StartsWith(old + "  +", StringComparison.Ordinal))
                                            return template.Current() + ": " + name.Current() + caliber.Substring(old.Length);
                            // An unrecognized/new numeric caliber remains data, not a guessed ID.
                            return template.Current() + value.Substring(source.Length);
                        }
                        if (value.StartsWith(source + " > ", StringComparison.Ordinal) || value.StartsWith(source + " < ", StringComparison.Ordinal))
                            return template.Current() + value.Substring(source.Length);
                    }
                }
                else if (template.Table == "Item")
                    foreach (var source in template.Sources)
                        if (value == source || value.StartsWith(source + "  +", StringComparison.Ordinal))
                            return template.Current() + value.Substring(source.Length);
            }
            return value;
        }

        private static string ProjectPatron(string body)
        {
            // GalleryText appends header, visitor sentence, then ONE raw joined-name row.
            // That row is opaque even if a custom name happens to equal an authored sentence.
            foreach (var template in Templates)
                if (template.Key == "patron_gallery_head")
                    for (var position = 0; position < body.Length; position++)
                        if ((position == 0 || body[position - 1] == '\n') && template.TryBlock(body, position, out var header))
                        {
                            var end = body.IndexOf('\n', position + header.Length + 1);
                            if (end < 0) end = body.Length;
                            return ProjectBlocks(body.Substring(0, end), "patron_") + body.Substring(end);
                        }
            return body;
        }
        private static string ProjectDialogue(string text)
        {
            foreach (var template in Templates)
                if ((template.Table == null && template.Key.StartsWith("order_", StringComparison.Ordinal)) || template.Table == "Dialogue")
                    if (template.TryExact(text, out var result)) return result;
            return text;
        }
        private static string ProjectExact(string text, string key)
        {
            foreach (var template in Templates) if (template.Key == key && template.TryExact(text, out var result)) return result;
            return text;
        }
        private static bool Recognized(string key, string text)
        {
            foreach (var template in Templates) if (template.Key == key && template.Matches(text)) return true;
            return false;
        }
        private static bool ContainsBlock(string key, string text)
        {
            if (text == null) return false;
            foreach (var template in Templates) if (template.Key == key && template.HasBlock(text)) return true;
            return false;
        }
        private static string ProjectBlocks(string text, string prefix)
        {
            // One pass over the original text, never recursively translate variable captures or
            // gallery-name rows. A custom name equal to another template is not a new template.
            var output = new StringBuilder();
            for (var position = 0; position < text.Length;)
            {
                Template chosen = null; Match match = null;
                if (position == 0 || text[position - 1] == '\n')
                    foreach (var template in Templates)
                        if (template.Table == null && template.Key.StartsWith(prefix, StringComparison.Ordinal) && template.TryBlock(text, position, out var candidate))
                            if (match == null || candidate.Length > match.Length) { chosen = template; match = candidate; }
                if (match != null) { output.Append(chosen.Render(match)); position += match.Length; }
                else output.Append(text[position++]);
            }
            return output.ToString();
        }
        private static string Current(string key) => ModHelper.GetLocalized(TargetModId, key);

        private static void AddOwnedTemplates()
        {
            foreach (var locale in _loaded.Localization.Values)
                foreach (var entry in locale)
                    if (OwnedKey(entry.Key)) AddTemplate(null, entry.Key, entry.Value);
        }
        private static bool OwnedKey(string key) => key.StartsWith("commission_slip_", StringComparison.Ordinal) ||
            key.StartsWith("arms_letter_", StringComparison.Ordinal) || key.StartsWith("patron_slip_", StringComparison.Ordinal) ||
            key.StartsWith("patron_ask_", StringComparison.Ordinal) || key == "patron_gallery_head" || key == "patron_gallery_bonus" ||
            key == "patron_gallery_none" || key == "order_pocket" || key == "order_compact" || key == "order_marksman" ||
            key == "order_conversion" || key == "order_training" || key == "order_concealed" || key == "order_boarding" || key == "order_syndicate";
        private static void AddTemplate(string table, string key, string source)
        {
            foreach (var template in Templates)
                if (template.Table == table && template.Key == key) { template.Add(source); return; }
            var created = new Template(table, key); created.Add(source); Templates.Add(created);
        }
        private sealed class Template
        {
            internal readonly string Table, Key;
            internal readonly List<string> Sources = new List<string>();
            private readonly List<Regex> _exact = new List<Regex>(), _blocks = new List<Regex>();
            private int _argumentCount;
            private static readonly string[] ArgumentGroups = { "p0", "p1", "p2", "p3", "p4", "p5", "p6", "p7", "p8", "p9" };
            internal Template(string table, string key) { Table = table; Key = key; }
            internal string Current()
            {
                switch (Table)
                {
                    case "Dialogue": return LocHelper.GetLocalizedDialogue(Key);
                    case "Mechanic": return LocHelper.GetLocalizedMechanic(Key);
                    case "Item": return LocHelper.GetLocalizedItem(Key);
                    default: return GunsmithLanguageOverlay.Current(Key);
                }
            }
            internal void Add(string source)
            {
                if (string.IsNullOrEmpty(source) || Sources.Contains(source)) return;
                var pattern = new StringBuilder();
                for (var i = 0; i < source.Length;)
                {
                    if (source[i] == '{' && i + 2 < source.Length && source[i + 1] >= '0' && source[i + 1] <= '9' && source[i + 2] == '}')
                    {
                        _argumentCount = Math.Max(_argumentCount, source[i + 1] - '0' + 1);
                        pattern.Append("(?<p").Append(source[i + 1]).Append(">[^\\r\\n]*?)"); i += 3;
                    }
                    else { pattern.Append(Regex.Escape(source[i].ToString())); i++; }
                }
                Sources.Add(source);
                _exact.Add(new Regex("\\A" + pattern + "\\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)));
                _blocks.Add(new Regex("(?:\\A|(?<=\\n))" + pattern + "(?=\\n|\\z)", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)));
            }
            internal bool Matches(string text)
            { if (text != null) foreach (var regex in _exact) if (regex.IsMatch(text)) return true; return false; }
            internal bool TryExact(string text, out string result)
            {
                if (text != null) foreach (var regex in _exact)
                { var match = regex.Match(text); if (match.Success) { result = Render(match); return true; } }
                result = text; return false;
            }
            internal bool HasBlock(string text)
            { foreach (var regex in _blocks) if (regex.IsMatch(text)) return true; return false; }
            internal bool TryBlock(string text, int position, out Match found)
            {
                foreach (var regex in _blocks)
                { var match = regex.Match(text, position); if (match.Success && match.Index == position) { found = match; return true; } }
                found = null; return false;
            }
            internal string Render(Match match)
            {
                if (_argumentCount == 0) return Current();
                var args = new object[_argumentCount];
                for (var i = 0; i < args.Length; i++) args[i] = match.Groups[ArgumentGroups[i]].Value;
                try { return string.Format(CultureInfo.CurrentCulture, Current(), args); }
                catch (FormatException) { return match.Value; }
            }
        }

        // Source-authority-bound vanilla order dialogue and requirement labels. No requirement
        // IDs or order identities are inferred from the currently active commission.
        private static void AddNativeTemplates()
        {
            AddTemplate("Mechanic", "mech_gun_firepower", "Firepower");
            AddTemplate("Mechanic", "mech_gun_firepower", "화력");
            AddTemplate("Mechanic", "mech_gun_style", "Style");
            AddTemplate("Mechanic", "mech_gun_style", "스타일");
            AddTemplate("Mechanic", "mech_gun_reliability", "Reliability");
            AddTemplate("Mechanic", "mech_gun_reliability", "신뢰성");
            AddTemplate("Mechanic", "mech_gun_recoil", "Recoil Control");
            AddTemplate("Mechanic", "mech_gun_recoil", "반동 제어");
            AddTemplate("Mechanic", "mech_gun_ergonomics", "Ergonomics");
            AddTemplate("Mechanic", "mech_gun_ergonomics", "조작성");
            AddTemplate("Mechanic", "mech_gun_accuracy", "Accuracy");
            AddTemplate("Mechanic", "mech_gun_accuracy", "명중률");
            AddTemplate("Mechanic", "mech_gun_size", "Size");
            AddTemplate("Mechanic", "mech_gun_size", "크기");
            AddTemplate("Mechanic", "mech_gun_suppressed", "Suppressed");
            AddTemplate("Mechanic", "mech_gun_suppressed", "소음기 장착");
            AddTemplate("Mechanic", "mech_caliber_22sr", ".22 SR");
            AddTemplate("Mechanic", "mech_caliber_10mm", "10mm");
            AddTemplate("Mechanic", "mech_caliber_45afp", ".45 AFP");
            AddTemplate("Mechanic", "mech_caliber_12gauge", "12 gauge");
            AddTemplate("Mechanic", "mech_caliber_12gauge", "12게이지");
            AddTemplate("Mechanic", "mech_gun_caliber", "Caliber");
            AddTemplate("Mechanic", "mech_gun_caliber", "구경");
            AddTemplate("Dialogue", "dialog_gun_order_req_accurate", "Need something accurate.");
            AddTemplate("Dialogue", "dialog_gun_order_req_accurate", "정확한 게 필요해.");
            AddTemplate("Dialogue", "dialog_gun_order_req_firepower", "Need something with serious firepower.");
            AddTemplate("Dialogue", "dialog_gun_order_req_firepower", "화력이 확실한 놈이 필요해.");
            AddTemplate("Dialogue", "dialog_gun_order_req_big", "Need something big and intimidating.");
            AddTemplate("Dialogue", "dialog_gun_order_req_big", "크고 위압적인 게 필요해.");
            AddTemplate("Dialogue", "dialog_gun_order_req_suppressed", "Got something accurate? Maybe a suppressed one?");
            AddTemplate("Dialogue", "dialog_gun_order_req_suppressed", "정확한 거 있나? 소음기 달린 걸로?");
            AddTemplate("Dialogue", "dialog_gun_order_req_stylish", "I need something stylish.");
            AddTemplate("Dialogue", "dialog_gun_order_req_stylish", "멋들어진 게 필요해.");
            AddTemplate("Dialogue", "dialog_gun_order_req_reliable_suppressed", "I need something reliable, bonus if it's suppressed.");
            AddTemplate("Dialogue", "dialog_gun_order_req_reliable_suppressed", "믿을 만한 게 필요해. 소음기까지 달려 있으면 금상첨화고.");
            AddTemplate("Dialogue", "dialog_gun_order_req_bigger", "I need something intimidating, the bigger the better.");
            AddTemplate("Dialogue", "dialog_gun_order_req_bigger", "위압적인 게 필요해. 클수록 좋아.");
            AddTemplate("Dialogue", "dialog_gun_order_req_general_basic", "Nothing fancy. A gun that shoots straight and does not jam.");
            AddTemplate("Dialogue", "dialog_gun_order_req_general_basic", "화려한 건 필요 없어. 똑바로 쏴지고 탄 걸림 없는 총이면 돼.");
            AddTemplate("Dialogue", "dialog_gun_order_req_general_mid", "I want a proper sidearm, well rounded.");
            AddTemplate("Dialogue", "dialog_gun_order_req_general_mid", "제대로 된 권총이 필요해. 두루두루 균형 잡힌 걸로.");
            AddTemplate("Dialogue", "dialog_gun_order_req_general_high", "A serious piece, no weak spots. Every detail you get right adds to the price.");
            AddTemplate("Dialogue", "dialog_gun_order_req_general_high", "제대로 된 물건으로, 약점 하나 없이. 디테일 하나 맞출 때마다 값을 더 쳐 주지.");
            AddTemplate("Dialogue", "dialog_gun_order_req_best", "Give me your best {0}. I pay what it is worth, and half again on top.");
            AddTemplate("Dialogue", "dialog_gun_order_req_best", "최고의 {0}을(를) 줘. 제값에 절반을 더 얹어 주지.");
            AddTemplate("Dialogue", "dialog_gun_order_req_handling", "I want something that handles well, steady and easy in the hand.");
            AddTemplate("Dialogue", "dialog_gun_order_req_handling", "다루기 좋은 걸로 원해. 안정적이고 손에 착 붙는 거.");
            AddTemplate("Dialogue", "dialog_gun_order_req_service", "Can you work on my {0}? I want it to do better. I pay for the parts you put on it.");
            AddTemplate("Dialogue", "dialog_gun_order_req_service", "내 {0} 좀 손봐 줄 수 있나? 성능을 좀 끌어올리고 싶어. 다는 부품값은 내가 낼게.");
            AddTemplate("Item", "item_silencer_name", "Suppressor");
            AddTemplate("Item", "item_silencer_name", "소음기");
            AddTemplate("Item", "item_silencer_makeshift_name", "Makeshift Suppressor");
            AddTemplate("Item", "item_silencer_makeshift_name", "급조 소음기");
        }
    }
}
