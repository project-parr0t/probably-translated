using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using TMPro;
using System.Security.Cryptography;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.Localization.Settings;

namespace ProbablyStolenKo
{
    // Finite display projections for the independently reviewed current Upper Levels assembly.
    // Neither native localization entries nor paper authoring data are ever rewritten.
    internal sealed class UpperLanguageOverlay
    {
        internal const string TargetModId = "upper_levels";
        private Harmony _harmony;
        private static UpperLanguageOverlay _current;
        private LoadedMod _owner;
        private Func<bool> _active;
        private Func<bool> _allGirls;
        private bool _korean;
        private bool _refreshRequested;
        private readonly Dictionary<string, Dictionary<string, NativeRule>> _native = new Dictionary<string, Dictionary<string, NativeRule>>(StringComparer.Ordinal);
        private readonly Dictionary<string, BookRule> _bookRules = new Dictionary<string, BookRule>(StringComparer.Ordinal);
        private readonly Dictionary<PaperBookData, BookState> _books = new Dictionary<PaperBookData, BookState>();
        private ConditionalWeakTable<PaperBookData, Edited> _editedTitles = new ConditionalWeakTable<PaperBookData, Edited>();
        private ConditionalWeakTable<PaperPageData, Edited> _editedPages = new ConditionalWeakTable<PaperPageData, Edited>();
        private ConditionalWeakTable<PaperBookRegistry.Entry, Edited> _seeded = new ConditionalWeakTable<PaperBookRegistry.Entry, Edited>();
        private readonly Dictionary<PaperBookRegistry.Entry, BookState> _entryStates = new Dictionary<PaperBookRegistry.Entry, BookState>();
        private readonly List<BookState> _obsolete = new List<BookState>();
        private readonly List<Visual> _visuals = new List<Visual>();
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
        private readonly Dictionary<string, object> _tables = new Dictionary<string, object>(StringComparer.Ordinal);
        private MethodBase _setTitle, _renamePage;
        private Action _requestRebuild;
        private Dictionary<TMP_Text, string> _wantedOriginals;
        private readonly Dictionary<TMP_Text, WantedVisual> _wanted = new Dictionary<TMP_Text, WantedVisual>();
        private readonly Dictionary<TMP_Text, WantedVisual> _cards = new Dictionary<TMP_Text, WantedVisual>();
        private readonly List<TMP_Text> _cardTexts = new List<TMP_Text>();
        private readonly List<TMP_Text> _obsoleteWanted = new List<TMP_Text>();
        private IReadOnlyDictionary<string, string> _overlayEntries;
        [ThreadStatic] private static string _producer;
        [ThreadStatic] private static PaperBookRegistry.Entry _pendingBook;
        [ThreadStatic] private static PaperPageData _pendingPage;

        internal void Apply(LoadedMod loaded) => Apply(loaded, null);

        internal void Apply(LoadedMod loaded, IReadOnlyDictionary<string, string> overlayEntries)
        {
            if (_harmony != null) return;
            if (loaded == null || loaded.Manifest == null || loaded.Manifest.ID != TargetModId || loaded.Assembly == null ||
                !MatchesSource())
                throw new InvalidOperationException("Unsupported Upper Levels display binding.");
            _owner = loaded;
            _overlayEntries = overlayEntries;
            var harmony = new Harmony("probably-stolen-ko-localization.upper-display");
            try
            {
                _active = ModReflect.StaticMethod<Func<bool>>("UpperLevels.Upper", "get_IsActive");
                _allGirls = ModReflect.StaticMethod<Func<bool>>("UpperLevels.KanePortrait", "IsAllGirlsEnabled");
                foreach (var rule in NativeRules())
                {
                    if (!_native.TryGetValue(rule.Table, out var table))
                        _native.Add(rule.Table, table = new Dictionary<string, NativeRule>(StringComparer.Ordinal));
                    table.Add(rule.Key, rule);
                }
                foreach (var rule in BookRules()) _bookRules.Add(rule.Id, rule);
                _requestRebuild = ModReflect.StaticMethod<Action>(typeof(PaperEditorWindow), "RequestRebuild");
                _korean = LocHelper.GetCurrentLocaleCode() == "ko";
                _current = this;
                InstallReplacementEdges(harmony);
                Patch(harmony, Required(typeof(LocHelper), "Get", new[] { typeof(string), typeof(string), typeof(object[]) }), transpiler: nameof(NativeTemplateTranspiler));
                Patch(harmony, Required(typeof(DropdownLocalizer), "UpdateOptions", Type.EmptyTypes), transpiler: nameof(NativeTemplateTranspiler));
                Patch(harmony, Required(typeof(ResolutionLocalizer), "UpdateOptions", Type.EmptyTypes), transpiler: nameof(NativeTemplateTranspiler));
                Patch(harmony, Required(typeof(LocSmartStringDebug), "PluralTest", new[] { typeof(string), typeof(string) }), transpiler: nameof(NativeTemplateTranspiler));
                Patch(harmony, Required(ModReflect.FindType("UpperLevels.Social.PoliceRecordSkin"), "KeyOf", new[] { typeof(string) }), postfix: nameof(PoliceKey));
                Patch(harmony, Required(ModReflect.FindType("UpperLevels.AllGirlsPhoneCompatPatch"), "Postfix", new[] { typeof(string), typeof(string).MakeByRefType(), typeof(bool) }), transpiler: nameof(PhoneTranspiler));
                Patch(harmony, Required(typeof(PaperEditorWindow), "BuildBookTab", new[] { typeof(CustomUIBuilder) }), transpiler: nameof(BookTabTranspiler), finalizer: nameof(ClearRenderContext));
                Patch(harmony, Required(typeof(PaperEditorWindow), "BuildPagesTab", new[] { typeof(CustomUIBuilder) }), transpiler: nameof(PagesTabTranspiler), finalizer: nameof(ClearRenderContext));
                Patch(harmony, Required(typeof(PaperEditorWindow), "TextField", new[] { typeof(CustomUIBuilder), typeof(string), typeof(string), typeof(Action<string>), typeof(Action<string>), typeof(string) }), postfix: nameof(FieldAdornment));
                _setTitle = Required(typeof(PaperEditor), "SetTitle", new[] { typeof(string) });
                _renamePage = Required(typeof(PaperEditor), "RenamePage", new[] { typeof(string) });
                Patch(harmony, _setTitle, prefix: nameof(EditingTitle));
                Patch(harmony, _renamePage, prefix: nameof(EditingPage));
                Patch(harmony, Required(typeof(PaperBookRegistry), "LoadFile", new[] { typeof(string), typeof(string) }), postfix: nameof(FileLoaded));
                Patch(harmony, Required(typeof(PaperBookRegistry), "ReloadFromDisk", new[] { typeof(PaperBookRegistry.Entry), typeof(bool) }), postfix: nameof(FileReloaded));
                Patch(harmony, Required(typeof(PaperBookRegistry), "Register", new[] { typeof(string), typeof(PaperBookData), typeof(string) }), postfix: nameof(Registered));
                Patch(harmony, Required(ModReflect.FindType("UpperLevels.PrivateExchange"), "OpenPaper", Type.EmptyTypes), prefix: nameof(ExchangeStart), finalizer: nameof(ProducerEnd));
                Patch(harmony, Required(ModReflect.FindType("UpperLevels.Professions.NavyAmmoPressGuide"), "OpenPaper", Type.EmptyTypes), prefix: nameof(AmmoStart), finalizer: nameof(ProducerEnd));
                Patch(harmony, Required(ModReflect.FindType("UpperLevels.Professions.Expedition.Lexicon"), "T", new[] { typeof(string), typeof(object[]) }), prefix: nameof(ExpeditionText));
                _harmony = harmony;
            }
            catch
            {
                harmony.UnpatchAll(harmony.Id);
                Clear();
                throw;
            }
        }

        private static bool MatchesSource()
        {
            var bytes = ModHelper.ReadModFileBytes(TargetModId, "UpperLevels.dll");
            if (bytes == null) return false;
            const string expected = "85094a2b9578234f9eb0148c3f5522769ba9a8fdd92f3525931adbe1e2f56a04";
            const string hex = "0123456789abcdef";
            using (var hash = SHA256.Create())
            {
                var digest = hash.ComputeHash(bytes);
                for (int i = 0; i < digest.Length; i++)
                    if (hex[digest[i] >> 4] != expected[i * 2] || hex[digest[i] & 15] != expected[i * 2 + 1]) return false;
            }
            return true;
        }

        // Called by the existing ready-update owner, after its CSV and binding work has settled.
        internal bool Refresh(string locale)
        {
            if (_harmony == null) return false;
            bool korean = locale == "ko";
            if (!_refreshRequested || _korean != korean)
            {
                _korean = korean;
                _refreshRequested = true;
                _requestRebuild(); // Native Tick waits for writable fields to lose focus.
            }
            // Late file loads are captured by hooks. Only seed each pre-existing entry once.
            foreach (var rule in _bookRules.Values)
            {
                var entry = PaperBookRegistry.Get(rule.FullId);
                if (entry != null && Mark(_seeded, entry)) CaptureFile(entry, false);
            }
            PruneInvalidStates();
            RefreshWanted();
            RefreshCards();
            RefreshVisuals(); // Existing labels change immediately, even while a field has focus.
            return true;
        }

        // Parent restores its dictionaries/bindings first. Only our own labels/assets are restored.
        internal void Restore()
        {
            try
            {
                if (_harmony != null) _harmony.UnpatchAll(_harmony.Id);
                foreach (var visual in _visuals) visual.Restore();
                foreach (var visual in _wanted.Values) visual.Restore();
                foreach (var visual in _cards.Values) visual.Restore();
            }
            finally { _harmony = null; Clear(); }
        }

        private void Clear()
        {
            if (ReferenceEquals(_current, this)) _current = null;
            foreach (var asset in _assets) if (asset != null) UnityEngine.Object.Destroy(asset);
            _assets.Clear(); _tables.Clear(); _native.Clear(); _books.Clear(); _bookRules.Clear();
            _entryStates.Clear(); _obsolete.Clear(); _wanted.Clear(); _obsoleteWanted.Clear();
            _cards.Clear(); _cardTexts.Clear();
            _editedTitles = new ConditionalWeakTable<PaperBookData, Edited>();
            _editedPages = new ConditionalWeakTable<PaperPageData, Edited>();
            _seeded = new ConditionalWeakTable<PaperBookRegistry.Entry, Edited>();
            _visuals.Clear(); _wantedOriginals = null;
            _owner = null; _active = null; _allGirls = null; _requestRebuild = null;
            _overlayEntries = null;
            _setTitle = _renamePage = null;
            _producer = null; _pendingBook = null; _pendingPage = null; _korean = false; _refreshRequested = false;
        }

        private bool Enabled => _owner != null && _owner.IsEnabled && _owner.Manifest != null && _owner.Manifest.ID == TargetModId;
        private bool Korean => Enabled && _korean && LocHelper.GetCurrentLocaleCode() == "ko";
        private bool ActiveKorean => Korean && _active();

        private static bool ExpeditionText(string key, object[] args, ref string __result)
        {
            var current = _current;
            if (current == null || !current._korean || string.IsNullOrEmpty(key)) return true;
            var entries = current._overlayEntries;
            if (entries == null || !entries.TryGetValue(key, out var template)) return true;
            __result = args == null || args.Length == 0
                ? template
                : string.Format(System.Globalization.CultureInfo.InvariantCulture, template, args);
            return false;
        }
        private PaperEditor Editor => ModReflect.GetStatic<PaperEditor>(typeof(PaperEditorWindow), "editor");

        private static MethodInfo Required(Type type, string name, Type[] args) =>
            ModReflect.Target(type, name, args) as MethodInfo ?? throw new MissingMethodException(type.FullName, name);
        private static void Patch(Harmony harmony, MethodBase method, string prefix = null, string postfix = null, string transpiler = null, string finalizer = null) =>
            harmony.Patch(method, prefix == null ? null : new HarmonyMethod(typeof(UpperLanguageOverlay), prefix),
                postfix == null ? null : new HarmonyMethod(typeof(UpperLanguageOverlay), postfix),
                transpiler == null ? null : new HarmonyMethod(typeof(UpperLanguageOverlay), transpiler),
                finalizer == null ? null : new HarmonyMethod(typeof(UpperLanguageOverlay), finalizer));


        // Static source caches may already have run before bridge readiness. Intercept only the
        // existing authored replacement VALUE at each bound consumer call, never its arrays/needles.
        private void InstallReplacementEdges(Harmony harmony)
        {
            string[] consumers = {
                "UpperLevels.DrMiller+RenamePatch", "UpperLevels.PrivateExchange+RenamePatch",
                "UpperLevels.Recycling+RenamePatch", "UpperLevels.UpperRules+PoliceRenamePatch",
                "UpperLevels.Social.ReputationPanel+PerkTextPatch", "UpperLevels.Social.WantedPosterText",
                "UpperLevels.JoeCardNamePatch"
            };
            for (int i = 0; i < consumers.Length; i++)
            {
                var args = i == 4 ? new[] { typeof(string), typeof(string), typeof(string).MakeByRefType() } :
                    i >= 5 ? new[] { typeof(PaperUIManager) } : new[] { typeof(string).MakeByRefType() };
                Patch(harmony, Required(ModReflect.FindType(consumers[i]), "Postfix", args),
                    prefix: i == 6 ? nameof(CardStart) : null, postfix: i == 6 ? nameof(CardEnd) : null,
                    transpiler: nameof(ReplacementTranspiler));
            }
            _wantedOriginals = ModReflect.GetStatic<Dictionary<TMP_Text, string>>(consumers[5], "originals");
        }
        private static int ReplacementScope(string type)
        {
            switch (type)
            {
                case "UpperLevels.DrMiller+RenamePatch": return 0;
                case "UpperLevels.PrivateExchange+RenamePatch": return 1;
                case "UpperLevels.Recycling+RenamePatch": return 2;
                case "UpperLevels.UpperRules+PoliceRenamePatch": return 3;
                case "UpperLevels.Social.ReputationPanel+PerkTextPatch": return 4;
                case "UpperLevels.Social.WantedPosterText": return 5;
                case "UpperLevels.JoeCardNamePatch": return 6;
                default: throw new InvalidOperationException("Unknown Upper replacement consumer.");
            }
        }
        private static IEnumerable<CodeInstruction> ReplacementTranspiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            int scope = ReplacementScope(__originalMethod.DeclaringType.FullName), count = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(string) && method.Name == "Replace" &&
                    method.ToString() == "System.String Replace(System.String, System.String)")
                {
                    var argument = new CodeInstruction(OpCodes.Ldc_I4, scope);
                    argument.MoveLabelsFrom(instruction);
                    argument.blocks.AddRange(instruction.blocks); instruction.blocks.Clear();
                    yield return argument;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(UpperLanguageOverlay), nameof(ReplaceAuthored));
                    count++;
                }
                yield return instruction;
            }
            int expected = scope == 3 || scope == 6 ? 4 : scope == 5 ? 1 : 2;
            if (count != expected) throw new InvalidOperationException("Upper replacement consumer edge changed.");
        }
        private static string ReplacementValue(int scope, string oldValue, string authoredValue, bool korean)
        {
            if (korean && scope >= 0 && scope < ReplacementRules.Length)
                foreach (var rule in ReplacementRules[scope])
                    if (rule.Old == oldValue && rule.Authored == authoredValue) return rule.Ko;
            return authoredValue;
        }
        private static string ReplaceAuthored(string input, string oldValue, string authoredValue, int scope)
        {
            var self = _current;
            bool korean = self != null && self.ActiveKorean;
            if (korean && scope == 6 && input == "조 와일드" && oldValue == "Joe Wild" && authoredValue == "Kai Wild")
                return "카이 와일드";
            return input.Replace(oldValue, ReplacementValue(scope, oldValue, authoredValue, korean));
        }
        private static string WantedValue(string source, bool korean)
        {
            foreach (var rule in ReplacementRules[5])
                source = source.Replace(rule.Old, korean ? rule.Ko : rule.Authored);
            return source;
        }
        private void RefreshWanted()
        {
            if (_wantedOriginals == null) return;
            foreach (var pair in _wanted)
                if (pair.Key == null || !_wantedOriginals.TryGetValue(pair.Key, out var source) || source != pair.Value.Source) _obsoleteWanted.Add(pair.Key);
            foreach (var target in _obsoleteWanted) { _wanted[target].Restore(); _wanted.Remove(target); }
            _obsoleteWanted.Clear();
            bool korean = ActiveKorean;
            foreach (var pair in _wantedOriginals)
            {
                if (pair.Key == null) continue;
                if (!_wanted.TryGetValue(pair.Key, out var visual))
                    _wanted.Add(pair.Key, visual = new WantedVisual(pair.Key, pair.Value));
                string current = pair.Key.text;
                // Native originals identifies this exact skin/TMP source. External unknown edits
                // remain unowned, including on subsequent frames; no repeated string construction.
                visual.Owned = current == visual.Raw || current == visual.Ko;
                if (!visual.Owned) { visual.Last = current; continue; }
                string value = korean ? visual.Ko : visual.Raw;
                if (current != value) pair.Key.text = value;
                visual.Last = value;
            }
        }
        private static void CardStart(PaperUIManager __0)
        {
            var self = _current;
            if (self == null || !self.Enabled || !self._active() || __0 == null ||
                __0.JoeWildBusinessCard == null || !__0.JoeWildBusinessCard.activeSelf) return;
            __0.JoeWildBusinessCard.GetComponentsInChildren(true, self._cardTexts);
            foreach (var text in self._cardTexts)
            {
                if (text == null) continue;
                string source = text.text;
                if (self._cards.TryGetValue(text, out var current) && (source == current.Raw || source == current.Ko)) continue;
                if (source == "조 와일드")
                    self._cards[text] = new WantedVisual(text, source, source, "카이 와일드");
                else
                    foreach (var rule in ReplacementRules[6])
                        if (source == rule.Old || source == rule.Authored)
                        {
                            self._cards[text] = new WantedVisual(text, source, rule.Authored, rule.Ko);
                            break;
                        }
            }
            self._cardTexts.Clear();
        }
        private static void CardEnd() { _current?.RefreshCards(); }
        private void RefreshCards()
        {
            bool korean = ActiveKorean;
            foreach (var pair in _cards)
            {
                if (pair.Key == null) { _obsoleteWanted.Add(pair.Key); continue; }
                var visual = pair.Value;
                string current = pair.Key.text;
                visual.Owned = current == visual.Raw || current == visual.Ko;
                if (!visual.Owned) { visual.Last = current; continue; }
                string value = korean ? visual.Ko : visual.Raw;
                if (current != value) pair.Key.text = value;
                visual.Last = value;
            }
            foreach (var target in _obsoleteWanted) _cards.Remove(target);
            _obsoleteWanted.Clear();
        }
        private sealed class WantedVisual
        {
            internal readonly TMP_Text Target;
            internal readonly string Source, Raw, Ko;
            internal string Last;
            internal bool Owned;
            internal WantedVisual(TMP_Text target, string source)
                : this(target, source, WantedValue(source, false), WantedValue(source, true)) { }
            internal WantedVisual(TMP_Text target, string source, string raw, string ko)
            { Target = target; Source = source; Raw = raw; Ko = ko; }
            internal void Restore() { if (Owned && Target != null && Target.text == Last) Target.text = Raw; }
        }
        private sealed class ReplacementRule
        {
            internal readonly string Old, Authored, Ko;
            internal ReplacementRule(string oldValue, string authoredValue, string ko) { Old = oldValue; Authored = authoredValue; Ko = ko; }
        }
        private static readonly ReplacementRule[][] ReplacementRules = new[]
        {
            new[]
            {
                new ReplacementRule("杰克逊博士", "米勒博士", "밀러 박사"),
                new ReplacementRule("杰克逊", "米勒", "밀러"),
                new ReplacementRule("Dr. Jackson", "Dr. Miller", "밀러 박사"),
                new ReplacementRule("Jackson", "Miller", "밀러"),
            },
            new[]
            {
                new ReplacementRule("地下交易所管理局", "私人交换会理事处", "비공개 거래소 이사회"),
                new ReplacementRule("地下交易所", "私人交换会", "비공개 거래소"),
                new ReplacementRule("S主席", "理事会", "이사회"),
                new ReplacementRule("Underground Exchange Authority", "Private Exchange Board", "비공개 거래소 이사회"),
                new ReplacementRule("Underground Exchange", "Private Exchange", "비공개 거래소"),
                new ReplacementRule("Chairman S.", "The Board", "이사회"),
            },
            new[]
            {
                new ReplacementRule("垃圾倾倒场", "回收站", "재활용장"),
                new ReplacementRule("垃圾场", "回收站", "재활용장"),
                new ReplacementRule("Dumping Grounds", "Recycling Station", "재활용장"),
                new ReplacementRule("Dumping Ground", "Recycling Station", "재활용장"),
                new ReplacementRule("dumping grounds", "recycling station", "재활용장"),
                new ReplacementRule("dumping ground", "recycling station", "재활용장"),
                new ReplacementRule("Junkyard", "Recycling Station", "재활용장"),
                new ReplacementRule("junkyard", "recycling station", "재활용장"),
            },
            new[]
            {
                new ReplacementRule("空间站治安部", "上层区警察局", "상층 구역 경찰서"),
                new ReplacementRule("治安部门", "警察局", "경찰서"),
                new ReplacementRule("治安部", "警察局", "경찰서"),
                new ReplacementRule("Station Security", "Upper Levels Police", "상층 구역 경찰"),
                new ReplacementRule("Security Department", "Police Department", "경찰서"),
                new ReplacementRule("Security Officer", "Police Officer", "경찰관"),
                new ReplacementRule("Security Requisition Officer", "Police Requisition Officer", "경찰 조달 담당관"),
                new ReplacementRule("Security Inspector", "Police Inspector", "경찰 검사관"),
                new ReplacementRule("Security Inspection", "Police Inspection", "경찰 검문"),
                new ReplacementRule("Security Record", "Police Record", "경찰 기록"),
                new ReplacementRule("Security Wanted List", "Police Wanted List", "경찰 수배자 명단"),
                new ReplacementRule("Security Protection", "Police Protection", "경찰의 보호"),
                new ReplacementRule("Call Security", "Call the Police", "경찰에 연락"),
                new ReplacementRule("report this customer to Security", "report this customer to the Police", "이 손님을 경찰에 신고"),
            },
            new[]
            {
                new ReplacementRule("空间站治安部", "上层区警察局", "상층 구역 경찰서"),
                new ReplacementRule("治安部", "警察局", "경찰서"),
                new ReplacementRule("革命军", "革命渗透部", "잠입국"),
                new ReplacementRule("Station Security", "Upper Levels Police", "상층 구역 경찰"),
                new ReplacementRule("Security", "Police", "경찰"),
            },
            new[]
            {
                new ReplacementRule("空间站治安部", "上层区警察局", "상층 구역 경찰서"),
                new ReplacementRule("治安部门", "警察局", "경찰서"),
                new ReplacementRule("治安部", "警察局", "경찰서"),
                new ReplacementRule("STATION SECURITY", "UPPER LEVELS POLICE", "상층 구역 경찰"),
                new ReplacementRule("Station Security", "Upper Levels Police", "상층 구역 경찰"),
                new ReplacementRule("SECURITY", "POLICE", "경찰"),
                new ReplacementRule("Security", "Police", "경찰"),
            },
            new[]
            {
                new ReplacementRule("乔·王尔德", "凯·王尔德", "카이 와일드"),
                new ReplacementRule("乔・王尔德", "凯・王尔德", "카이 와일드"),
                new ReplacementRule("Joe Wild", "Kai Wild", "카이 와일드"),
                new ReplacementRule("JOE WILD", "KAI WILD", "카이 와일드"),
            },
        };

        // This substitutes a detached, cached entry BEFORE Unity's own formatter executes.
        // It does not skip LocHelper.Get, rerun any Upper postfix, or touch a live native table.
        private static StringTableEntry ProjectEntry(StringTable table, StringTableEntry entry, Locale locale)
        {
            var self = _current;
            if (self == null || table == null || entry == null || !self.ActiveKorean) return entry;
            if (locale != null && locale.Identifier.Code != "ko") return entry;
            if (table.LocaleIdentifier.Code != "ko") return entry;
            var tableName = table.TableCollectionName;
            var key = entry.Key;
            if (tableName == null || key == null || !self._native.TryGetValue(tableName, out var rules) || !rules.TryGetValue(key, out var rule) ||
                entry.KeyId != rule.Id || entry.Value != rule.Source) return entry;
            bool smart = entry.IsSmart;
            if (ReferenceEquals(rule.Native, entry) && rule.Projected != null && rule.Smart == smart) return rule.Projected;
            if (!self._tables.TryGetValue(tableName, out var detached))
            {
                var ownTable = ScriptableObject.CreateInstance<StringTable>();
                var ownShared = UnityEngine.Object.Instantiate(table.SharedData);
                self._assets.Add(ownTable); self._assets.Add(ownShared);
                ownTable.SharedData = ownShared;
                ownTable.LocaleIdentifier = table.LocaleIdentifier;
                self._tables.Add(tableName, detached = ownTable);
            }
            var detachedTable = (StringTable)detached;
            var projected = detachedTable.AddEntry(rule.Id, rule.Ko);
            projected.IsSmart = smart;
            rule.Native = entry; rule.Projected = projected; rule.CachedTable = detached; rule.Smart = smart;
            return projected;
        }

        private static string LocalizedArray(LocalizedStringDatabase database, TableReference table, TableEntryReference entry,
            Locale locale, FallbackBehavior fallback, object[] arguments) =>
            LocalizedList(database, table, entry, arguments, locale, fallback);

        private static string LocalizedList(LocalizedStringDatabase database, TableReference table, TableEntryReference entry,
            IList<object> arguments, Locale locale, FallbackBehavior fallback)
        {
            var self = _current;
            if (self != null && self.ActiveKorean && table.ReferenceType == TableReference.Type.Name &&
                self._native.TryGetValue(table.TableCollectionName, out var rules) &&
                entry.ReferenceType == TableEntryReference.Type.Name && rules.ContainsKey(entry.Key))
            {
                var selected = locale == null ? LocalizationSettings.SelectedLocale : locale;
                var result = database.GetTableEntry(table, entry, selected, fallback);
                var projected = ProjectEntry(result.Table, result.Entry, selected);
                if (projected != null && !ReferenceEquals(projected, result.Entry))
                {
                    // This is Unity's own GenerateLocalizedString formatting operation, through
                    // its public entry API. Keep the database's normal missing-text path intact.
                    string value = projected.GetLocalizedString(selected == null ? null : selected.Formatter,
                        arguments, selected as UnityEngine.Localization.Pseudo.PseudoLocale);
                    if (!string.IsNullOrEmpty(value)) return value;
                }
            }
            return database.GetLocalizedString(table, entry, arguments, locale, fallback);
        }

        private static IEnumerable<CodeInstruction> NativeTemplateTranspiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            int arrays = 0, lists = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Callvirt && instruction.operand is MethodInfo method &&
                    method.DeclaringType == typeof(LocalizedStringDatabase) && method.Name == "GetLocalizedString")
                {
                    // These are the two existing, reviewed LocHelper.Get call operands, not
                    // a reflected external target or a patch of Unity's formatter itself.
                    string signature = method.ToString();
                    string wrapper;
                    if (signature.EndsWith("UnityEngine.Localization.Locale, UnityEngine.Localization.Settings.FallbackBehavior, System.Object[])", StringComparison.Ordinal))
                    { wrapper = nameof(LocalizedArray); arrays++; }
                    else if (signature.Contains("System.Collections.Generic.IList`1[System.Object]"))
                    { wrapper = nameof(LocalizedList); lists++; }
                    else throw new InvalidOperationException("LocHelper localization call contract changed.");
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(UpperLanguageOverlay), wrapper);
                }
                yield return instruction;
            }
            bool helper = __originalMethod.DeclaringType == typeof(LocHelper);
            bool debug = __originalMethod.DeclaringType == typeof(LocSmartStringDebug);
            if (arrays != (debug ? 0 : 1) || lists != (helper || debug ? 1 : 0))
                throw new InvalidOperationException("Game native-template display edges changed.");
        }

        private static void PoliceKey(string __0, ref string __result)
        {
            if (__result != null || _current == null || !_current.ActiveKorean || __0 == null) return;
            // Only this skin's key recognizer receives these aliases; control keys remain intact.
            switch (__0.Trim())
            {
                case "보안부": case "경찰서": case "상층 구역 경찰": __result = "inte_sec_departement"; break;
                case "보안 기록": case "경찰 기록": __result = "inte_sec_record"; break;
                case "하층 구역": case "상층 구역": __result = "inte_sec_lower_levels"; break;
                case "보안대": case "경찰": __result = "inte_security"; break;
            }
        }

        // Replace ONLY the two output operands. Original __state, AllGirls, wild2 and old-value
        // tests execute unchanged; no unscoped 我 replacement or guessed Korean self-reference.
        private static IEnumerable<CodeInstruction> PhoneTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            int name = 0, pronoun = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldstr && (string)instruction.operand == "凯·王尔德")
                { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(UpperLanguageOverlay), nameof(PhoneName)); name++; }
                else if (instruction.opcode == OpCodes.Ldstr && (string)instruction.operand == "我")
                { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(UpperLanguageOverlay), nameof(PhonePronoun)); pronoun++; }
                yield return instruction;
            }
            if (name != 1 || pronoun != 1) throw new InvalidOperationException("Upper AllGirls phone output contract changed.");
        }
        private static string PhoneName() => _current != null && _current.ActiveKorean && _current._allGirls() ? "카이 와일드" : "凯·王尔德";
        private static string PhonePronoun() => _current != null && _current.ActiveKorean && _current._allGirls() ? "저" : "我";

        private static void ExchangeStart(out string __state) { __state = _producer; _producer = "ul_pex_list"; }
        private static void AmmoStart(out string __state) { __state = _producer; _producer = "ul_ammo_press_guide"; }
        private static Exception ProducerEnd(Exception __exception, string __state) { _producer = __state; return __exception; }
        private static void Registered(PaperBookRegistry.Entry __result)
        {
            var self = _current;
            if (self == null || !self.Enabled || __result == null || __result.modId != TargetModId) return;
            self.PruneReplaced(__result);
            if (__result.bookId != _producer || __result.data == null || __result.data.id != _producer) return;
            var state = new BookState(__result, null);
            for (int i = 0; i < __result.data.pages.Count; i++)
            {
                var page = __result.data.pages[i];
                string source = "Page " + (i + 1);
                if (page.name == source && !self._editedPages.TryGetValue(page, out _))
                    state.Pages.Add(page, new LabelRule(source, "페이지 " + (i + 1)));
            }
            self.Remember(state);
        }
        private static void FileLoaded(PaperBookRegistry.Entry __result) { _current?.CaptureFile(__result, true); }
        private static void FileReloaded(PaperBookRegistry.Entry __0, bool __result) { if (__result) _current?.CaptureFile(__0, true); }

        private void CaptureFile(PaperBookRegistry.Entry entry, bool observedLoad)
        {
            if (entry != null) PruneReplaced(entry);
            if (!Enabled || entry == null || entry.modId != TargetModId || entry.data == null || entry.data.id != entry.bookId ||
                !_bookRules.TryGetValue(entry.bookId, out var rule) || _books.ContainsKey(entry.data)) return;
            // A cached editor object has no trustworthy pre-install edit history. Never infer it.
            var editor = Editor;
            if (!observedLoad && editor != null && ReferenceEquals(editor.Data, entry.data)) return;
            string expected = Path.GetFullPath(Path.Combine(_owner.FolderPath, "Books", rule.Id + ".json"));
            if (string.IsNullOrEmpty(entry.path) || !string.Equals(Path.GetFullPath(entry.path), expected, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                byte[] bytes = ModHelper.ReadModFileBytes(TargetModId, "Books/" + rule.Id + ".json");
                if (bytes == null) return;
                using (var hash = SHA256.Create())
                    if (BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant() != rule.Hash) return;
                string json = ModHelper.ReadModFileText(TargetModId, "Books/" + rule.Id + ".json");
                if (json == null) return;
                var canonical = PaperJson.ParseBook(json, rule.Id);
                if (canonical == null || PaperJson.Serialize(canonical) != PaperJson.Serialize(entry.data)) return;
                var state = new BookState(entry, rule.Title);
                for (int i = 0; i < rule.Pages.Length && i < entry.data.pages.Count; i++)
                {
                    var page = entry.data.pages[i];
                    if (page.name == rule.Pages[i].Source && !_editedPages.TryGetValue(page, out _)) state.Pages.Add(page, rule.Pages[i]);
                }
                Remember(state);
            }
            catch (IOException) { /* Unavailable/changed source provenance: leave this object untouched. */ }
            catch (UnauthorizedAccessException) { /* Same fail-closed provenance rule. */ }
        }

        private BookState State(PaperBookRegistry.Entry entry)
        {
            if (entry == null || entry.modId != TargetModId || entry.data == null || entry.data.id != entry.bookId ||
                !ReferenceEquals(PaperBookRegistry.Get(entry.fullId), entry) || !_books.TryGetValue(entry.data, out var state) ||
                !ReferenceEquals(state.Entry, entry) || state.Id != entry.bookId || state.FullId != entry.fullId) return null;
            return state;
        }
        private bool TitleKnown(BookState state) => state != null && state.Current && state.Title != null && !_editedTitles.TryGetValue(state.Data, out _) && state.Data.title == state.Title.Source;
        private bool PageKnown(BookState state, PaperPageData page) => state != null && state.Current && page != null && !_editedPages.TryGetValue(page, out _) &&
            state.Data.pages.Contains(page) && state.Pages.TryGetValue(page, out var rule) && page.name == rule.Source;
        private sealed class Edited { internal static readonly Edited Instance = new Edited(); }
        private static bool Mark<T>(ConditionalWeakTable<T, Edited> table, T key) where T : class
        { if (table.TryGetValue(key, out _)) return false; table.Add(key, Edited.Instance); return true; }
        private void Remember(BookState state)
        { PruneReplaced(state.Entry); _books[state.Data] = state; _entryStates[state.Entry] = state; }
        private void PruneReplaced(PaperBookRegistry.Entry entry)
        {
            if (_entryStates.TryGetValue(entry, out var state) && !ReferenceEquals(entry.data, state.Data)) Forget(state);
        }
        private void PruneInvalidStates()
        {
            foreach (var state in _entryStates.Values)
                if (!ReferenceEquals(state.Entry.data, state.Data) || state.Entry.modId != TargetModId || state.Entry.bookId != state.Id ||
                    state.Entry.fullId != state.FullId || state.Data.id != state.Id || !ReferenceEquals(PaperBookRegistry.Get(state.FullId), state.Entry)) _obsolete.Add(state);
            foreach (var state in _obsolete) Forget(state);
            _obsolete.Clear();
        }
        private void Forget(BookState state)
        {
            state.Current = false; state.Version++;
            for (int i = _visuals.Count - 1; i >= 0; i--)
                if (ReferenceEquals(_visuals[i].State, state)) { _visuals[i].Restore(); _visuals.RemoveAt(i); }
            _books.Remove(state.Data); _entryStates.Remove(state.Entry);
        }
        private static void EditingTitle(PaperEditor __instance)
        {
            var self = _current;
            if (self != null && __instance.Entry != null && __instance.Entry.modId == TargetModId && __instance.Data != null)
            {
                Mark(self._editedTitles, __instance.Data);
                if (self._books.TryGetValue(__instance.Data, out var state)) state.Version++;
            }
        }
        private static void EditingPage(PaperEditor __instance)
        {
            var self = _current;
            if (self != null && __instance.Entry != null && __instance.Entry.modId == TargetModId && __instance.CurrentPageData != null)
            {
                Mark(self._editedPages, __instance.CurrentPageData);
                if (self._books.TryGetValue(__instance.Data, out var state)) state.Version++;
            }
        }

        private static string BookTitle(PaperBookRegistry.Entry entry)
        {
            _pendingBook = entry;
            return entry.Title; // This exact raw value also remains the writable/serialization value.
        }
        private static string PageName(PaperPageData page) { _pendingPage = page; return page.name; }
        private static CustomUIBuilder BookButton(CustomUIBuilder b, string text, Action action, string id)
        {
            var entry = _pendingBook; _pendingBook = null;
            var self = _current;
            var state = self?.State(entry);
            string suffix = entry == null ? null : "  (" + entry.bookId + ")";
            if (state == null || !self.TitleKnown(state) || text != entry.Title + suffix) return b.AddButton(text, action, id);
            var visual = new Visual(state, null, "", suffix, false);
            b.AddButton(visual.Value(self), action, id);
            visual.Element = b.Last; visual.Last = visual.Value(self); self._visuals.Add(visual);
            return b;
        }
        private static CustomUIBuilder PageButton(CustomUIBuilder b, string text, Action action, string id)
        {
            var page = _pendingPage; _pendingPage = null;
            var self = _current;
            var editor = self?.Editor;
            var state = self?.State(editor == null ? null : editor.Entry);
            if (state == null || !self.PageKnown(state, page)) return b.AddButton(text, action, id);
            int index = state.Data.pages.IndexOf(page);
            string prefix = (index + 1) + ". ";
            string suffix = string.IsNullOrEmpty(page.template) ? "" : "  [" + page.template + "]";
            if (text != prefix + page.name + suffix) return b.AddButton(text, action, id);
            var visual = new Visual(state, page, prefix, suffix, false);
            b.AddButton(visual.Value(self), action, id);
            visual.Element = b.Last; visual.Last = visual.Value(self); self._visuals.Add(visual);
            return b;
        }

        private static IEnumerable<CodeInstruction> BookTabTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            int titles = 0;
            var title = Required(typeof(PaperBookRegistry.Entry), "get_Title", Type.EmptyTypes);
            var button = Required(typeof(CustomUIBuilder), "AddButton", new[] { typeof(string), typeof(Action), typeof(string) });
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(title)) { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(UpperLanguageOverlay), nameof(BookTitle)); titles++; }
                else if (instruction.Calls(button)) { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(UpperLanguageOverlay), nameof(BookButton)); }
                yield return instruction;
            }
            if (titles != 1) throw new InvalidOperationException("Paper editor book-title display edge changed.");
        }
        private static IEnumerable<CodeInstruction> PagesTabTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            int names = 0;
            var button = Required(typeof(CustomUIBuilder), "AddButton", new[] { typeof(string), typeof(Action), typeof(string) });
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldfld && instruction.operand is FieldInfo field && field.DeclaringType == typeof(PaperPageData) && field.Name == "name")
                {
                    // Native IL has the list-label read first, and the writable field read second.
                    if (++names == 1) { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(UpperLanguageOverlay), nameof(PageName)); }
                }
                else if (instruction.Calls(button)) { instruction.opcode = OpCodes.Call; instruction.operand = AccessTools.Method(typeof(UpperLanguageOverlay), nameof(PageButton)); }
                yield return instruction;
            }
            // The list expression reads the same field twice (IsNullOrEmpty + displayed name).
            if (names != 3) throw new InvalidOperationException("Paper editor page-name display edges changed.");
        }
        private static Exception ClearRenderContext(Exception __exception)
        { _pendingBook = null; _pendingPage = null; return __exception; }

        private static void FieldAdornment(CustomUIBuilder __0, string __2, Action<string> __3)
        {
            var self = _current;
            var editor = self?.Editor;
            if (editor == null || __3 == null || !ReferenceEquals(__3.Target, editor)) return;
            var state = self.State(editor.Entry);
            PaperPageData page = null;
            if (__3.Method == self._setTitle)
            { if (!self.TitleKnown(state) || __2 != state.Title.Source) return; }
            else if (__3.Method == self._renamePage)
            { page = editor.CurrentPageData; if (!self.PageKnown(state, page) || __2 != page.name) return; }
            else return;
            // The ordinary TextField has already received the EXACT stored value and callbacks.
            // AddLabel(text,id) is a separate read-only adornment, not a second writable value.
            var visual = new Visual(state, page, "", "", true);
            __0.AddLabel(visual.Value(self), null);
            visual.Element = __0.Last; visual.Last = visual.Value(self);
            visual.SetVisible(self.Korean); self._visuals.Add(visual);
        }

        private void RefreshVisuals()
        {
            bool korean = Korean;
            for (int i = _visuals.Count - 1; i >= 0; i--)
            {
                var visual = _visuals[i];
                if (visual.Element == null || !visual.Element.IsAlive || visual.Element.text == null || visual.Element.GetText() != visual.Last)
                { _visuals.RemoveAt(i); continue; }
                string value = visual.Value(this, korean);
                if (value != visual.Last) { visual.Element.SetText(value); visual.Last = value; }
                if (visual.Adornment) visual.SetVisible(korean && visual.CachedKnown);
            }
        }

        private sealed class Visual
        {
            internal readonly BookState State;
            internal readonly PaperPageData Page;
            internal readonly string Prefix, Suffix;
            internal readonly bool Adornment;
            internal CustomUIElement Element;
            internal string Last;
            private bool _hasValue, _locale, _visible = true;
            private int _version, _pageCount;
            private string _raw, _value;
            internal bool CachedKnown;
            internal Visual(BookState state, PaperPageData page, string prefix, string suffix, bool adornment)
            { State = state; Page = page; Prefix = prefix; Suffix = suffix; Adornment = adornment; }
            internal bool Known(UpperLanguageOverlay self) => State.Current &&
                (Page == null ? self.TitleKnown(State) : self.PageKnown(State, Page));
            internal string Raw => Page == null ? State.Entry.Title : (string.IsNullOrEmpty(Page.name) ? "(unnamed)" : Page.name);
            internal string Value(UpperLanguageOverlay self) => Value(self, self.Korean);
            internal string Value(UpperLanguageOverlay self, bool korean)
            {
                string raw = Raw;
                int count = State.Data.pages.Count;
                if (_hasValue && _locale == korean && _version == State.Version && _pageCount == count && _raw == raw) return _value;
                _hasValue = true; _locale = korean; _version = State.Version; _pageCount = count; _raw = raw;
                CachedKnown = Known(self);
                return _value = Prefix + (korean && CachedKnown ? (Page == null ? State.Title.Ko : State.Pages[Page].Ko) : raw) + Suffix;
            }
            internal void SetVisible(bool visible)
            { if (_visible != visible) { Element.SetVisible(visible); _visible = visible; } }
            internal void Restore()
            {
                if (Element == null || !Element.IsAlive) return;
                if (Adornment) { UnityEngine.Object.Destroy(Element.root); return; }
                if (Element.text != null && Element.GetText() == Last) Element.SetText(Prefix + Raw + Suffix);
            }
        }
        private sealed class BookState
        {
            internal readonly PaperBookRegistry.Entry Entry;
            internal readonly string Id, FullId;
            internal readonly PaperBookData Data;
            internal readonly LabelRule Title;
            internal readonly Dictionary<PaperPageData, LabelRule> Pages = new Dictionary<PaperPageData, LabelRule>();
            internal bool Current = true;
            internal int Version;
            internal BookState(PaperBookRegistry.Entry entry, LabelRule title) { Entry = entry; Data = entry.data; Id = entry.bookId; FullId = entry.fullId; Title = title; }
        }
        private sealed class LabelRule
        {
            internal readonly string Source, Ko;
            internal LabelRule(string source, string ko) { Source = source; Ko = ko; }
        }
        private sealed class BookRule
        {
            internal readonly string Id, Hash, FullId;
            internal readonly LabelRule Title;
            internal readonly LabelRule[] Pages;
            internal BookRule(string id, string hash, LabelRule title, LabelRule[] pages) { Id = id; Hash = hash; FullId = TargetModId + ":" + id; Title = title; Pages = pages; }
        }
        private sealed class NativeRule
        {
            internal readonly string Table, Key, Source, Ko;
            internal readonly long Id;
            internal object Native, CachedTable;
            internal StringTableEntry Projected;
            internal bool Smart;
            internal NativeRule(string table, string key, long id, string source, string ko)
            { Table = table; Key = key; Id = id; Source = source; Ko = ko; }
        }

        // Sources below are decoded with the bound KoreanMod.Unescape TSV rules, before
        // matching Unity's canonical entry.Value. Unity retains its normal smart/format pipeline.
        private static NativeRule[] NativeRules() => new[]
        {
            new NativeRule("Mechanic", "mech_transmitter_desc_security", 193096504360961L, "송신 대상: <b>정거장 보안대</b>", "송신 대상: <b>상층 구역 경찰</b>"),
            new NativeRule("Mechanic", "mech_transmitter_desc_revolution", 193096504360964L, "송신 대상: <b>혁명군 본부</b>", "송신 대상: <b>잠입국 본부</b>"),
            new NativeRule("Mechanic", "mech_nightlog_promo_offer", 916830324310016L, "지하 거래소에 새로운 판촉 상품이 올라왔습니다", "비공개 거래소에 새로운 판촉 상품이 올라왔습니다"),
            new NativeRule("Mechanic", "mech_nightlog_burglary_insured", 916830341087241L, "도둑이 들어 {0}을(를) 도난당했지만, 조 와일드의 부하들이 도둑을 찾아내 아침에 물건을 되찾아 왔습니다.", "도둑이 들어 {0}을(를) 도난당했지만, 카이 와일드의 부하들이 도둑을 찾아내 아침에 물건을 되찾아 왔습니다."),
            new NativeRule("Mechanic", "event_normal_mob_justice_desc", 951840645365815L, "부정직한 가게 주인에게 질린 하층 구역 시민들이 직접 응징에 나서고 있습니다. 정거장 보안대는 진정해 줄 것을 호소했습니다.", "부정직한 가게 주인에게 질린 하층 구역 시민들이 직접 응징에 나서고 있습니다. 상층 구역 경찰은 진정해 줄 것을 호소했습니다."),
            new NativeRule("Mechanic", "event_normal_cruise_ship_desc", 951840645365836L, "유람선이 상층 구역에 정박해 관광객을 쏟아 내고 있습니다. 호기심 많은 일부 방문객은 하층 구역까지 내려올 것으로 보입니다. 정거장 보안대는 방문 기간 동안 시민들에게 예의를 지켜 달라고 당부했습니다.", "유람선이 상층 구역에 정박해 관광객을 쏟아 내고 있습니다. 호기심 많은 일부 방문객은 하층 구역까지 내려올 것으로 보입니다. 상층 구역 경찰은 방문 기간 동안 시민들에게 예의를 지켜 달라고 당부했습니다."),
            new NativeRule("Mechanic", "afterhour_jackson_warning", 1269254297796640L, "바닥에 남겨 둔 아이템은 잭슨 박사가 조수를 보내 회수해 갑니다. 정말 떠나시겠습니까?", "바닥에 남겨 둔 아이템은 밀러 박사가 조수를 보내 회수해 갑니다. 정말 떠나시겠습니까?"),
            new NativeRule("Mechanic", "request_jackson_energy_requester", 1281055945179212L, "잭슨 박사", "밀러 박사"),
            new NativeRule("Mechanic", "mech_afterhour_event_georgio_desc", 82272727956504583L, "조르지오가 폐기장에 와서 당신을 도와줍니다.", "조르지오가 재활용장에 와서 당신을 도와줍니다."),
            new NativeRule("Mechanic", "mech_afterhour_event_jackson_closed_desc", 82891237086773249L, "잭슨 박사는 월요일마다 문을 닫는 것 같습니다.", "밀러 박사는 월요일마다 문을 닫는 것 같습니다."),
            new NativeRule("Mechanic", "mech_end_reactor_desc", 84419578428178447L, "범죄에 가까운 방치 끝에 급조한 원자로가 결국 버티지 못했다. 폭발은 가게와 그 주변 블록을 통째로 날려 버렸다. 보안대는 잭슨 박사의 연루 여부에 대해 수사에 착수했다.", "범죄에 가까운 방치 끝에 급조한 원자로가 결국 버티지 못했다. 폭발은 가게와 그 주변 블록을 통째로 날려 버렸다. 경찰은 밀러 박사의 연루 여부에 대해 수사에 착수했다."),
            new NativeRule("Mechanic", "mech_nightlog_serpico_food", 88074413698498560L, "폐기장에 서피코를 위한 음식 {0} kcal를 두고 왔습니다 ({1} / {2} kcal).", "재활용장에 서피코를 위한 음식 {0} kcal를 두고 왔습니다 ({1} / {2} kcal)."),
            new NativeRule("Mechanic", "note_serpico_letter_body_1", 88074413698498561L, "서피코예요. 탈출하다가 총에 맞았어요. 지금은 폐기장에 있어요. 친절한 폐품 수집꾼이 상처를 치료해 주고, 이 편지도 전해 주기로 했어요.", "서피코예요. 탈출하다가 총에 맞았어요. 지금은 재활용장에 있어요. 친절한 폐품 수집꾼이 상처를 치료해 주고, 이 편지도 전해 주기로 했어요."),
            new NativeRule("Mechanic", "note_serpico_letter_body_3", 88074413698498563L, "큰 부탁을 하나 드려야겠어요. 폐기장에 {0} kcal어치 음식을 갖다 주실 수 있을까요? 그냥 바닥에 놓고 가시면 돼요. 아무도 없을 때 제가 가져갈게요.", "큰 부탁을 하나 드려야겠어요. 재활용장에 {0} kcal어치 음식을 갖다 주실 수 있을까요? 그냥 바닥에 놓고 가시면 돼요. 아무도 없을 때 제가 가져갈게요."),
            new NativeRule("Mechanic", "event_serpico_dead_news", 88074413698498565L, "보안 요원, 폐기장에서 시신으로 발견", "경찰관, 재활용장에서 시신으로 발견"),
            new NativeRule("Mechanic", "event_serpico_dead_desc", 88074413698498566L, "부패 혐의로 조사를 받던 서피코 생도가 폐기장에서 숨진 채 발견되었습니다. 보안부는 현재까지 더 이상의 세부 사항을 밝히지 않고 있습니다.", "부패 혐의로 조사를 받던 서피코 생도가 재활용장에서 숨진 채 발견되었습니다. 경찰서는 현재까지 더 이상의 세부 사항을 밝히지 않고 있습니다."),
            new NativeRule("Mechanic", "event_serpico_rev_desc", 88074413698498568L, "정거장 보안대 내부의 부패를 폭로하는 문서가 정거장 전역에 공개되었습니다. 하급 요원 여러 명이 형사 기소될 처지에 놓였습니다. 고위 간부 중 책임을 진 사람은 아무도 없습니다.", "상층 구역 경찰 내부의 부패를 폭로하는 문서가 정거장 전역에 공개되었습니다. 하급 요원 여러 명이 형사 기소될 처지에 놓였습니다. 고위 간부 중 책임을 진 사람은 아무도 없습니다."),
            new NativeRule("Mechanic", "mech_nightlog_serpico_food_georgio", 90521366449405952L, "조르지오가 폐기장에 서피코를 위한 뉴트리프루트 한 상자를 두고 갔습니다.", "조르지오가 재활용장에 서피코를 위한 뉴트리프루트 한 상자를 두고 갔습니다."),
            new NativeRule("Dialogue", "dialog_georgio_nuclear_2", 420216459542573L, "어젯밤 자네가 폐기장에 물건을 두고 가는 걸 조르지오가 봤다네...", "어젯밤 자네가 재활용장에 물건을 두고 가는 걸 조르지오가 봤다네..."),
            new NativeRule("Dialogue", "dialog_georgio_loan_decline_2", 420216459542588L, "우주선을 완성하는 데 필요한 건 조르지오가 폐기장에서 주워 오면 되니까!", "우주선을 완성하는 데 필요한 건 조르지오가 재활용장에서 주워 오면 되니까!"),
            new NativeRule("Dialogue", "dialog_eleanor5_8", 420216463736916L, "그래서 폐기장에서 폐품을 주워 보기로 했어요,", "그래서 재활용장에서 폐품을 주워 보기로 했어요,"),
            new NativeRule("Dialogue", "dialog_serpico6_5", 420216463736954L, "당분간 폐기장에 숨어 있을게요.", "당분간 재활용장에 숨어 있을게요."),
            new NativeRule("Dialogue", "dialog_cartel_intro_12", 420216472125559L, "넌 이제 13구역 카르텔의 것이다.", "넌 이제 6구역 카르텔의 것이다."),
            new NativeRule("Dialogue", "dialog_janitor_ue_4", 420216476319842L, "우리가 지하 거래소를 운영하거든.", "우리가 비공개 거래소를 운영하거든."),
            new NativeRule("Dialogue", "dialog_janitor_ue_9", 420216476319847L, "지하 거래소의 제일 좋은 점이 뭔지 알아?", "비공개 거래소의 제일 좋은 점이 뭔지 알아?"),
            new NativeRule("Dialogue", "dialog_janitor_ue_fence_7", 420216476319856L, "기억해 둬, 지하 거래소는", "기억해 둬, 비공개 거래소는"),
            new NativeRule("Dialogue", "dialog_network_intro_7", 420216476319876L, "공급책, 정보원, 심지어 보안 요원까지!", "공급책, 정보원, 심지어 경찰관까지!"),
            new NativeRule("Dialogue", "dialog_sec_wanted_intro_2", 420216476319891L, "보안부 소속입니다.", "경찰서 소속입니다."),
            new NativeRule("Dialogue", "dialog_inventor_intro_2", 420216480514059L, "반갑습니다, 잭슨 박사라고 불러 주세요.", "반갑습니다, 밀러 박사라고 불러 주세요."),
            new NativeRule("Dialogue", "dialog_minor_scav_haul_6", 420216480514140L, "폐기장이 더 안전하긴 한데,", "재활용장이 더 안전하긴 한데,"),
            new NativeRule("Dialogue", "dialog_mentor_afterhours_4", 517302702096407L, "폐기장 가는 길은 아직 기억하지?", "재활용장 가는 길은 아직 기억하지?"),
            new NativeRule("Dialogue", "dialog_sec_req_officer_1", 517302710485034L, "안녕하십니까. 보안부를 대표해 보급품을 구매하러 왔습니다.", "안녕하십니까. 경찰서를 대표해 보급품을 구매하러 왔습니다."),
            new NativeRule("Dialogue", "dialog_wild_upgrade_reminder_2", 30060411785887751L, "잭슨 박사도 자네가 통 안 찾아온다고 하더군.", "밀러 박사도 자네가 통 안 찾아온다고 하더군."),
            new NativeRule("Dialogue", "dialog_georgio_assist_4", 89710422366404613L, "이제 조르지오가 폐기장에서 도움을 제공한다네.", "이제 조르지오가 재활용장에서 도움을 제공한다네."),
            new NativeRule("Dialogue", "dialog_georgio_assist_accept_1", 89710422366404616L, "훌륭해! 오늘 밤 폐기장에서 조르지오와 만나세.", "훌륭해! 오늘 밤 재활용장에서 조르지오와 만나세."),
            new NativeRule("Dialogue", "dialog_georgio_serpico_letter_2", 90055627598774280L, "조르지오가 폐기장에서 웬 젊은이를 만났지.", "조르지오가 재활용장에서 웬 젊은이를 만났지."),
            new NativeRule("Dialogue", "dialog_eleanor6_5", 90295236874256403L, "그래서 계속 폐기장에서 폐품을 주워서 찾은 걸 당신한테 팔려고요.", "그래서 계속 재활용장에서 폐품을 주워서 찾은 걸 당신한테 팔려고요."),
            new NativeRule("Dialogue", "dialog_eleanor_scav_3", 90295236874256408L, "이번에 폐기장에서 찾은 거예요.", "이번에 재활용장에서 찾은 거예요."),
            new NativeRule("Dialogue", "dialog_eleanor9_free_3", 90295236874256451L, "이제 엄마랑 같이 폐기장에서 폐품을 주워요. 예전 같은 삶은 아니지만, 우리 삶이에요.", "이제 엄마랑 같이 재활용장에서 폐품을 주워요. 예전 같은 삶은 아니지만, 우리 삶이에요."),
            new NativeRule("Dialogue", "dialog_hypertech_smuggler_1", 90598789849333768L, "조 와일드가 보내서 왔어. 빨리 끝내자고.", "카이 와일드가 보내서 왔어. 빨리 끝내자고."),
            new NativeRule("Dialogue", "dialog_georgio_serpico_food_unable_1", 92502523311341570L, "흠... 그런데 요즘 자네가 폐기장에 갈 수 없다고 조르지오가 들었네.", "흠... 그런데 요즘 자네가 재활용장에 갈 수 없다고 조르지오가 들었네."),
            new NativeRule("MainMenu", "option_instant_security", 167337202128044033L, "보안대 즉시 호출", "경찰 즉시 호출"),
            new NativeRule("Item", "item_screwdriver_desc", 140582828425232L, "이것을 지니고 있으면 폐기장에서 폐품을 수집할 때 나사를 10% 더 얻습니다.", "이것을 지니고 있으면 재활용장에서 폐품을 수집할 때 나사를 10% 더 얻습니다."),
            new NativeRule("Item", "item_welder_desc", 140582828425235L, "고장 난 기계를 분해해 고철을 회수하는 데 쓸 수 있습니다. 소지한 상태로 폐기장을 뒤지면 고철을 10% 더 얻습니다.", "고장 난 기계를 분해해 고철을 회수하는 데 쓸 수 있습니다. 소지한 상태로 재활용장을 뒤지면 고철을 10% 더 얻습니다."),
            new NativeRule("Item", "item_wire_cutter_desc", 140582828425238L, "고장 난 기계를 분해해 전선을 회수하는 데 쓸 수 있습니다. 소지한 상태로 폐기장을 뒤지면 전선을 10% 더 얻습니다.", "고장 난 기계를 분해해 전선을 회수하는 데 쓸 수 있습니다. 소지한 상태로 재활용장을 뒤지면 전선을 10% 더 얻습니다."),
            new NativeRule("Item", "item_sec_box_name", 140582828425267L, "보안부 보급 상자", "경찰서 보급 상자"),
            new NativeRule("Item", "item_sec_box_desc", 140582828425268L, "잠긴 상자입니다. 정거장 보안대 무기고 표식이 붙어 있습니다. 보급품이 가득 들어 있습니다. 출입 카드가 필요합니다.", "잠긴 상자입니다. 상층 구역 경찰 무기고 표식이 붙어 있습니다. 보급품이 가득 들어 있습니다. 출입 카드가 필요합니다."),
            new NativeRule("Item", "item_evidence_box_name", 140582828425275L, "보안부 증거물 보관함", "경찰서 증거물 보관함"),
            new NativeRule("Item", "item_evidence_box_desc", 140582828425277L, "잠긴 상자입니다. 정거장 보안대 증거물 보관소행 라벨이 붙어 있습니다. 값진 물건입니다. 출입 카드가 필요합니다.", "잠긴 상자입니다. 상층 구역 경찰 증거물 보관소행 라벨이 붙어 있습니다. 값진 물건입니다. 출입 카드가 필요합니다."),
            new NativeRule("Item", "item_stun_baton_desc", 140582832619530L, "기절(STUN) 모드와 살상(HARM) 모드를 갖춘 표준 지급 전기 진압봉입니다. 정거장의 질서를 유지하는 보안 요원들이 상시 휴대합니다.", "기절(STUN) 모드와 살상(HARM) 모드를 갖춘 표준 지급 전기 진압봉입니다. 정거장의 질서를 유지하는 경찰관들이 상시 휴대합니다."),
            new NativeRule("Item", "item_intel_sec_name", 140582832619540L, "보안 기록", "경찰 기록"),
            new NativeRule("Item", "item_intel_sec_flavor", 140582832619541L, "보안부에 있는 당신의 보안 기록 파일 사본.", "경찰서에 있는 당신의 경찰 기록 파일 사본."),
            new NativeRule("Item", "item_flashlight_desc", 140582832619544L, "튼튼한 고성능 손전등입니다. 지니고 있으면 폐기장에서 폐품을 뒤질 때 다칠 확률이 줄어듭니다.", "튼튼한 고성능 손전등입니다. 지니고 있으면 재활용장에서 폐품을 뒤질 때 다칠 확률이 줄어듭니다."),
            new NativeRule("Item", "item_sec_keycard_desc", 140582832619595L, "정거장 보안대용 일회용 키카드입니다. 보안부 출입 권한이 필요한 잠금장치를 열 수 있습니다.", "상층 구역 경찰용 일회용 키카드입니다. 경찰서 출입 권한이 필요한 잠금장치를 열 수 있습니다."),
            new NativeRule("Item", "item_joe_card_name", 140582832619610L, "명함 (조 와일드)", "명함 (카이 와일드)"),
            new NativeRule("Item", "item_sec_slip_desc", 140582832619632L, "보안부가 사건에 출동한 뒤 발급하는 전표입니다.", "경찰서가 사건에 출동한 뒤 발급하는 전표입니다."),
            new NativeRule("Item", "item_wanted_paper_name", 140582832619633L, "보안대 수배자 명단", "경찰 수배자 명단"),
            new NativeRule("Item", "item_exchange_directive_name", 140582832619665L, "지하 거래소 지침서", "비공개 거래소 지침서"),
            new NativeRule("Item", "item_portable_water_purifier_flavor", 43892318390763524L, "상층 구역에서 흔히 쓰는 일회용 고급 정수기. 버려진 것들이 폐기장으로 흘러들어 오는데, 아직 몇 번은 더 쓸 만하다.", "상층 구역에서 흔히 쓰는 일회용 고급 정수기. 버려진 것들이 재활용장으로 흘러들어 오는데, 아직 몇 번은 더 쓸 만하다."),
            new NativeRule("Item", "item_lou_toy_box_flavor", 87855056523411464L, "보안부의 증거물 보관함을 개조한 것 같다. 안에 든 건 아무것도 건드리지 않는 게 좋겠다.", "경찰서의 증거물 보관함을 개조한 것 같다. 안에 든 건 아무것도 건드리지 않는 게 좋겠다."),
            new NativeRule("NetworkUpgrade", "network_SEC_GRACE_desc", 5617922916369L, "와일드가 정치적 영향력을 행사해, 보안 검사관이 원래라면 수감될 만한 밀수품을 발견하더라도 경고만 받고 풀려나게 해 줍니다. 단 한 번만 쓸 수 있는 청탁입니다.", "와일드가 정치적 영향력을 행사해, 경찰 검사관이 원래라면 수감될 만한 밀수품을 발견하더라도 경고만 받고 풀려나게 해 줍니다. 단 한 번만 쓸 수 있는 청탁입니다."),
            new NativeRule("NetworkUpgrade", "network_INSPECTION_INFORMANT_desc", 5617922916372L, "와일드가 보안부 내부의 정보원을 소개해 줍니다. 매일 밤 수수료를 내는 동안, 정보원이 보안대의 정기 검문을 미리 알려 줍니다. 불시 검문에는 도움을 줄 수 없습니다.", "와일드가 경찰서 내부의 정보원을 소개해 줍니다. 매일 밤 수수료를 내는 동안, 정보원이 경찰의 정기 검문을 미리 알려 줍니다. 불시 검문에는 도움을 줄 수 없습니다."),
            new NativeRule("NetworkUpgrade", "network_GUN_PERMIT_III_desc", 5617927110675L, "와일드가 당신을 대신해 협상하여, 보통 정거장 보안대 병참장교에게만 발급되는 무기 허가증을 받아 줍니다. 상급 밀수품 총기와 탄약을 합법적으로 거래할 수 있습니다. 허가증은 보안대 평판이 {0} 이상이 되어야 발급됩니다.", "와일드가 당신을 대신해 협상하여, 보통 상층 구역 경찰 병참장교에게만 발급되는 무기 허가증을 받아 줍니다. 상급 밀수품 총기와 탄약을 합법적으로 거래할 수 있습니다. 허가증은 경찰 평판이 {0} 이상이 되어야 발급됩니다."),
            new NativeRule("NetworkUpgrade", "network_JACKSON1_title", 5617927110682L, "잭슨 투자 I", "밀러 투자 I"),
            new NativeRule("NetworkUpgrade", "network_JACKSON1_desc", 5617927110683L, "와일드가 잭슨 박사를 설득해 당신의 소액 투자를 받게 합니다. 박사의 예산과 방문 시 구매 가능한 재고가 영구적으로 늘어납니다. 잭슨 박사가 항상 모듈을 재고로 보유합니다.", "와일드가 밀러 박사를 설득해 당신의 소액 투자를 받게 합니다. 박사의 예산과 방문 시 구매 가능한 재고가 영구적으로 늘어납니다. 밀러 박사가 항상 모듈을 재고로 보유합니다."),
            new NativeRule("NetworkUpgrade", "network_JACKSON2_title", 5617927110684L, "잭슨 투자 II", "밀러 투자 II"),
            new NativeRule("NetworkUpgrade", "network_JACKSON2_desc", 5617927110685L, "와일드가 잭슨 박사를 설득해 당신의 추가 투자를 받게 합니다. 박사의 예산과 방문 시 구매 가능한 재고가 영구적으로 늘어납니다. 잭슨 박사가 항상 추가 모듈을 재고로 보유합니다.", "와일드가 밀러 박사를 설득해 당신의 추가 투자를 받게 합니다. 박사의 예산과 방문 시 구매 가능한 재고가 영구적으로 늘어납니다. 밀러 박사가 항상 추가 모듈을 재고로 보유합니다."),
            new NativeRule("NetworkUpgrade", "network_PLANT_DNA_desc", 86607919089238016L, "DNA 조작기, 유전자 스캐너, 빈 DNA 데이터 디스크를 즉시 받습니다. 잭슨 박사가 이제 DNA 조작 장비를 재고로 보유합니다.", "DNA 조작기, 유전자 스캐너, 빈 DNA 데이터 디스크를 즉시 받습니다. 밀러 박사가 이제 DNA 조작 장비를 재고로 보유합니다."),
            new NativeRule("NetworkUpgrade", "network_JACKSON_SPECIAL_STOCK_desc", 88049254111428616L, "잭슨 박사가 월요일마다 오직 당신만을 위해 문을 열고, 희귀한 물건들로 꾸린 특별 재고를 웃돈을 붙여 판매합니다.", "밀러 박사가 월요일마다 오직 당신만을 위해 문을 열고, 희귀한 물건들로 꾸린 특별 재고를 웃돈을 붙여 판매합니다."),
            new NativeRule("NetworkUpgrade", "network_HYPERTECH_SMUGGLER_desc", 93775592042577920L, "조 와일드가 하이퍼테크 물품을 취급하는 밀수꾼을 소개해 줍니다. 하이퍼테크는 정거장의 산업 수준으로는 도저히 만들 수 없는 기술입니다. 하이퍼테크 밀수꾼 야간 서비스가 해금됩니다.", "카이 와일드가 하이퍼테크 물품을 취급하는 밀수꾼을 소개해 줍니다. 하이퍼테크는 정거장의 산업 수준으로는 도저히 만들 수 없는 기술입니다. 하이퍼테크 밀수꾼 야간 서비스가 해금됩니다."),
            new NativeRule("NetworkUpgrade", "network_ENDORSEMENT1_desc", 93775592042577923L, "조 와일드가 직접 당신의 가게를 보증합니다. 방문하는 손님의 예산이 {0}% 늘어납니다.", "카이 와일드가 직접 당신의 가게를 보증합니다. 방문하는 손님의 예산이 {0}% 늘어납니다."),
            new NativeRule("NetworkUpgrade", "network_ENDORSEMENT2_desc", 93775592042577925L, "조 와일드가 자기 최고의 연줄들에게 당신의 가게를 띄워 줍니다. 방문하는 손님의 예산이 추가로 {0}% 늘어납니다.", "카이 와일드가 자기 최고의 연줄들에게 당신의 가게를 띄워 줍니다. 방문하는 손님의 예산이 추가로 {0}% 늘어납니다."),
            new NativeRule("NetworkUpgrade", "network_ENDORSEMENT3_desc", 93775592042577927L, "조 와일드가 자기 이름을 걸고 당신의 가게를 밀어줍니다. 방문하는 손님의 예산이 추가로 {0}% 늘어납니다.", "카이 와일드가 자기 이름을 걸고 당신의 가게를 밀어줍니다. 방문하는 손님의 예산이 추가로 {0}% 늘어납니다."),
            new NativeRule("ClientName", "name_joe", 1565721935872L, "조 와일드", "카이 와일드"),
            new NativeRule("ClientName", "name_joe_assistant", 96070660967415808L, "조 와일드의 조수", "카이 와일드의 조수"),
            new NativeRule("ClientName", "name_security_officer", 96403726340505604L, "보안 요원", "경찰관"),
            new NativeRule("ClientName", "name_joe_wild", 96434149128978476L, "조 와일드", "카이 와일드"),
            new NativeRule("ClientName", "name_dr._jackson", 96434149128978481L, "잭슨 박사", "밀러 박사"),
            new NativeRule("ClientName", "name_security_requisition_officer", 96434149128978491L, "보안대 조달 담당관", "경찰 조달 담당관"),
            new NativeRule("ClientName", "name_security_inspector", 96434149128978502L, "보안 검사관", "경찰 검사관"),
            new NativeRule("ClientName", "name_shady_security_inspector", 96434149128978505L, "수상한 보안 검사관", "수상한 경찰 검사관"),
            new NativeRule("ClientName", "name_lazy_security_inspector", 96434149128978506L, "게으른 보안 검사관", "게으른 경찰 검사관"),
            new NativeRule("ClientName", "faction_name_cartel", 98647732059422724L, "13구역 카르텔", "6구역 카르텔"),
            new NativeRule("ClientName", "name_security_inspector_corpo", 102613085076635648L, "기업 보안 검사관", "기업 경찰 검사관"),
            new NativeRule("ClientName", "location_dumping_grounds", 103108984169086976L, "폐기장", "재활용장"),
            new NativeRule("RepPerkTable", "rep_perk_LLPILLAR_desc", 10773372649481L, "이제 조 와일드와 잭슨 박사에게서 {0}% 할인을 받습니다.", "이제 카이 와일드와 밀러 박사에게서 {0}% 할인을 받습니다."),
            new NativeRule("RepPerkTable", "rep_perk_LLAVOIDED_desc", 10773372649493L, "모든 공급업자가 전화를 받지 않습니다. 특별한 경우를 제외하면 잭슨 박사가 더 이상 가게를 방문하지 않습니다.", "모든 공급업자가 전화를 받지 않습니다. 특별한 경우를 제외하면 밀러 박사가 더 이상 가게를 방문하지 않습니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_REQUISITION_desc", 10773372649499L, "보안대 조달 담당관이 가끔 가게에 들러 식품과 의료품을 구매합니다. 이들과 거래하면 평판이 오릅니다.", "경찰 조달 담당관이 가끔 가게에 들러 식품과 의료품을 구매합니다. 이들과 거래하면 평판이 오릅니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_REQUISITION_flavor", 10773372649500L, "정거장 보안대도 누군가에게서는 보급품을 받아야 한다. 값은 제대로 쳐 줄 것이다.", "상층 구역 경찰도 누군가에게서는 보급품을 받아야 한다. 값은 제대로 쳐 줄 것이다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_ALARM_IGNORED_desc", 10773372649502L, "보안대가 더 이상 경보에 출동하지 않습니다.", "경찰이 더 이상 경보에 출동하지 않습니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_WATCHLIST_desc", 10773372649505L, "보안대가 당신을 감시 명단에 올렸습니다. 당신에 대한 모든 수사가 {0}배 빠르게 진행됩니다.", "경찰이 당신을 감시 명단에 올렸습니다. 당신에 대한 모든 수사가 {0}배 빠르게 진행됩니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_WATCHLIST_flavor", 10773372649506L, "당신의 악명이 정거장 보안대의 눈에 띄었다. 고개를 숙이고 살아라. 아니면 그 고개가 날아간다.", "당신의 악명이 상층 구역 경찰의 눈에 띄었다. 고개를 숙이고 살아라. 아니면 그 고개가 날아간다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_PRIORITY_flavor", 10773372649509L, "오늘도 어김없이, 당신 이름이 적힌 사건 파일이 정거장 보안대장의 책상에 올라간다...", "오늘도 어김없이, 당신 이름이 적힌 사건 파일이 상층 구역 경찰서장의 책상에 올라간다..."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_THOROUGH_INSPECTION_desc", 10773372649511L, "보안대가 더 이상 게으르거나 수상한 검사관을 보내지 않습니다. 또한 검문이 더 잦아집니다.", "경찰이 더 이상 게으르거나 수상한 검사관을 보내지 않습니다. 또한 검문이 더 잦아집니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_CONTRABAND_TOLERANCE_desc", 10773372649514L, "검문 중 발견된 밀수품에 대해 보안대가 법이 허용하는 최고 수위로 처벌합니다.", "검문 중 발견된 밀수품에 대해 경찰이 법이 허용하는 최고 수위로 처벌합니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_IMMEDIATE_ARREST_desc", 10773372649517L, "증거가 있든 없든, 보안대가 당신을 즉시 체포해 수감합니다.", "증거가 있든 없든, 경찰이 당신을 즉시 체포해 수감합니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_PROTECTION_name", 10773376843776L, "보안대의 보호", "경찰의 보호"),
            new NativeRule("RepPerkTable", "rep_perk_SEC_PROTECTION_desc", 10773376843777L, "보안대와의 평판이 좋아 도둑이 가게를 노리기를 꺼립니다.", "경찰과의 평판이 좋아 도둑이 가게를 노리기를 꺼립니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_PROTECTION_flavor", 10773376843778L, "정거장 보안대의 눈길을 받는 게 늘 나쁜 일만은 아니다.", "상층 구역 경찰의 눈길을 받는 게 늘 나쁜 일만은 아니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_SURPLUS_name", 10773376843779L, "보안대 잉여물자", "경찰 잉여물자"),
            new NativeRule("RepPerkTable", "rep_perk_SEC_SURPLUS_desc", 10773376843780L, "보안대 잉여물자 상인이 가끔 가게를 방문합니다.", "경찰 잉여물자 상인이 가끔 가게를 방문합니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_SURPLUS_flavor", 10773376843781L, "정거장 보안대가 무기와 방어구를 포함한 퇴역 장비를 당신에게 팔기로 했다.", "상층 구역 경찰이 무기와 방어구를 포함한 퇴역 장비를 당신에게 팔기로 했다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_RELIABLE_VENDOR_desc", 10773376843783L, "보안대 잉여물자 상인의 물건이 좋아지고, 보안대 소속 손님이 쓸 수 있는 크레딧이 {0}% 늘어납니다.", "경찰 잉여물자 상인의 물건이 좋아지고, 경찰 소속 손님이 쓸 수 있는 크레딧이 {0}% 늘어납니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_RELIABLE_VENDOR_flavor", 10773376843784L, "믿을 만한 납품업자임을 증명했다. 정거장 보안대는 당신과 더 많은 거래를 할 의향이 있다.", "믿을 만한 납품업자임을 증명했다. 상층 구역 경찰은 당신과 더 많은 거래를 할 의향이 있다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_VIP_desc", 10773376843786L, "보안대와의 평판이 매우 뛰어나 도둑이 더 이상 가게를 노리지 않습니다. 검문 대상에서도 제외됩니다.", "경찰과의 평판이 매우 뛰어나 도둑이 더 이상 가게를 노리지 않습니다. 검문 대상에서도 제외됩니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_VIP_flavor", 10773376843787L, "당신은 건드릴 수 없는 존재다. 보안대가 뒤를 봐주고 있고, 누구도 당신에게 손대게 두지 않는다.", "당신은 건드릴 수 없는 존재다. 경찰이 뒤를 봐주고 있고, 누구도 당신에게 손대게 두지 않는다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_TRUSTED_desc", 10773376843789L, "검문 빈도가 줄고 모든 수사가 더 느리게 진행됩니다. 보안대 작전이 임박하면 사전 경고를 받습니다.", "검문 빈도가 줄고 모든 수사가 더 느리게 진행됩니다. 경찰 작전이 임박하면 사전 경고를 받습니다."),
            new NativeRule("RepPerkTable", "rep_perk_SEC_TRUSTED_flavor", 10773376843790L, "신뢰받는다는 건 보안대에 덜 시달린다는 뜻이다. 이제 검문은 가뭄에 콩 나듯 온다.", "신뢰받는다는 건 경찰에 덜 시달린다는 뜻이다. 이제 검문은 가뭄에 콩 나듯 온다."),
            new NativeRule("RepPerkTable", "rep_perk_BM_DISTRUSTED_desc", 10773376843795L, "암시장 손님이 더 이상 밀수품을 팔지 않습니다. 지하 거래소 출입이 금지됩니다. 청소 서비스 비용이 두 배가 됩니다.", "암시장 손님이 더 이상 밀수품을 팔지 않습니다. 비공개 거래소 출입이 금지됩니다. 청소 서비스 비용이 두 배가 됩니다."),
            new NativeRule("RepPerkTable", "rep_perk_BM_UNINSURABLE_flavor", 10773376843799L, "암시장에서의 악명 탓에 조 와일드조차 더는 보험을 들어 줄 수 없다. 이제 믿을 건 자신뿐이다.", "암시장에서의 악명 탓에 카이 와일드조차 더는 보험을 들어 줄 수 없다. 이제 믿을 건 자신뿐이다."),
            new NativeRule("RepPerkTable", "rep_perk_UL_PETITION_name", 10773376843827L, "보안대 청원", "경찰 청원"),
            new NativeRule("RepPerkTable", "rep_perk_UL_PETITION_desc", 10773376843828L, "보안대 평판이 {0}배 빠르게 떨어지고, 진행 중인 수사가 {1:P0} 더 빠르게 진행됩니다.", "경찰 평판이 {0}배 빠르게 떨어지고, 진행 중인 수사가 {1:P0} 더 빠르게 진행됩니다."),
            new NativeRule("RepPerkTable", "rep_perk_UL_PETITION_flavor", 10773376843829L, "상층 구역이 영향력을 동원해, 당신을 더 면밀히 감시하라고 보안대에 청원했다.", "상층 구역이 영향력을 동원해, 당신을 더 면밀히 감시하라고 경찰에 청원했다."),
            new NativeRule("RepPerkTable", "rep_perk_REV_FRIEND_name", 10773376843833L, "혁명군의 친구", "잠입국의 친구"),
            new NativeRule("RepPerkTable", "rep_perk_REV_FRIEND_desc", 10773376843834L, "대부분의 혁명군 사건을 사전에 통보받습니다.", "대부분의 잠입국 사건을 사전에 통보받습니다."),
            new NativeRule("RepPerkTable", "rep_perk_REV_BLACKLISTED_desc", 10773376843840L, "혁명군에 동조하는 손님이 가게를 찾을 확률이 줄어듭니다.", "잠입국에 동조하는 손님이 가게를 찾을 확률이 줄어듭니다."),
            new NativeRule("RepPerkTable", "rep_perk_REV_REQUEST_name", 10773376843842L, "혁명군 장터 의뢰", "잠입국 장터 의뢰"),
            new NativeRule("RepPerkTable", "rep_perk_REV_REQUEST_desc", 10773376843843L, "여러 혁명군 세포 조직으로부터 가끔 장터 의뢰를 받습니다.", "여러 잠입국 세포 조직으로부터 가끔 장터 의뢰를 받습니다."),
            new NativeRule("RepPerkTable", "rep_perk_REV_RAID_LOOT_desc", 10773376843846L, "혁명군 대원이 가끔 들러 급습에서 챙긴 전리품을 처분합니다. 평판이 높을수록 가격이 좋아집니다.", "잠입국 대원이 가끔 들러 급습에서 챙긴 전리품을 처분합니다. 평판이 높을수록 가격이 좋아집니다."),
            new NativeRule("RepPerkTable", "rep_perk_REV_QUARTERMASTER_name", 10773376843848L, "혁명군 병참장교", "잠입국 병참장교"),
            new NativeRule("RepPerkTable", "rep_perk_REV_QUARTERMASTER_desc", 10773376843849L, "혁명군 병참장교가 가끔 가게에 들러 재료를 할인가에 판매합니다. 평판이 높을수록 할인 폭이 커집니다.", "잠입국 병참장교가 가끔 가게에 들러 재료를 할인가에 판매합니다. 평판이 높을수록 할인 폭이 커집니다."),
            new NativeRule("PerkTable", "perk_sawyer_crew_desc", 9267625902095L, "지하 거래소를 시작부터 이용할 수 있습니다. 가게가 훼손되지 않는 한 청소 서비스는 항상 무료입니다. 훼손 복구 비용이 크게 줄어듭니다.", "비공개 거래소를 시작부터 이용할 수 있습니다. 가게가 훼손되지 않는 한 청소 서비스는 항상 무료입니다. 훼손 복구 비용이 크게 줄어듭니다."),
            new NativeRule("PerkTable", "perk_proficient_scavenger_desc", 9267625902131L, "폐기장을 방문할 때마다 탐색 행동을 최대 2회 추가로 수행할 수 있습니다.", "재활용장을 방문할 때마다 탐색 행동을 최대 2회 추가로 수행할 수 있습니다."),
            new NativeRule("PerkTable", "perk_degenerative_osteoarthritis_desc", 74930876442263552L, "폐기장에서의 폐품 수집은 첫 주 동안 정상적으로 가능합니다. 이후 한 주가 지날 때마다 최대 수집 횟수가 1씩 줄어듭니다. 최대 횟수가 {0} 미만으로 떨어지면 더 이상 수집할 수 없습니다. 일반 가게 주인은 일일 최대 {1}회로 시작합니다. 외용 약물 붕대 {2}개를 추가로 가지고 시작합니다.", "재활용장에서의 폐품 수집은 첫 주 동안 정상적으로 가능합니다. 이후 한 주가 지날 때마다 최대 수집 횟수가 1씩 줄어듭니다. 최대 횟수가 {0} 미만으로 떨어지면 더 이상 수집할 수 없습니다. 일반 가게 주인은 일일 최대 {1}회로 시작합니다. 외용 약물 붕대 {2}개를 추가로 가지고 시작합니다."),
            new NativeRule("PerkTable", "perk_maimed_desc", 88102180804673542L, "폐기장을 이용할 수 없습니다. 폐품 수집을 전혀 할 수 없습니다.", "재활용장을 이용할 수 없습니다. 폐품 수집을 전혀 할 수 없습니다."),
            new NativeRule("PerkTable", "perk_careful_scavenger_desc", 89630520883593219L, "폐기장을 방문할 때마다 수행할 수 있는 행동이 {0}회 줄어들지만, 탐색 중에 절대 다치지 않습니다.", "재활용장을 방문할 때마다 수행할 수 있는 행동이 {0}회 줄어들지만, 탐색 중에 절대 다치지 않습니다."),
            new NativeRule("PerkTable", "perk_makeshift_reactor_desc", 89630520883593230L, "정거장 전력망에서 영구적으로 분리되어 정전의 영향을 받지 않습니다. 잭슨 박사에게서 산, 업그레이드 가능한 급조 초소형 원자로를 가지고 시작합니다. 가게에 전력을 공급하지만 주기적으로 수리해야 합니다.", "정거장 전력망에서 영구적으로 분리되어 정전의 영향을 받지 않습니다. 밀러 박사에게서 산, 업그레이드 가능한 급조 초소형 원자로를 가지고 시작합니다. 가게에 전력을 공급하지만 주기적으로 수리해야 합니다."),
            new NativeRule("UI", "inte_sec_call", 78608509747200L, "보안대에 지원 요청", "경찰에 지원 요청"),
            new NativeRule("UI", "inte_sec_departement", 93578957761069056L, "보안부", "경찰서"),
            new NativeRule("UI", "inte_sec_record", 93579052590088192L, "보안 기록", "경찰 기록"),
            new NativeRule("UI", "intel_mentor_note_afterhours_body", 97530854897401860L, " 하루 장사를 마치고 가게 문을 닫으면, 섹터 곳곳에 있는 장소 중 한 곳에 들를 시간이 날 거야.\n 폐기장에는 언제든 다시 가서 쓸 만한 걸 뒤져 볼 수 있어. 다만 배낭이 없으면 가게로 많이 챙겨 오진 못해.\n 뒤지다가 다칠 때를 대비해서 상처에 감을 붕대도 하나 챙겨 가. 크게 다치면 며칠은 밖에 못 나가니까.", " 하루 장사를 마치고 가게 문을 닫으면, 섹터 곳곳에 있는 장소 중 한 곳에 들를 시간이 날 거야.\n 재활용장에는 언제든 다시 가서 쓸 만한 걸 뒤져 볼 수 있어. 다만 배낭이 없으면 가게로 많이 챙겨 오진 못해.\n 뒤지다가 다칠 때를 대비해서 상처에 감을 붕대도 하나 챙겨 가. 크게 다치면 며칠은 밖에 못 나가니까."),
            new NativeRule("UI", "intel_mentor_note_inspection_title", 97530854897401867L, "멘토의 메모: 보안대 검문", "멘토의 메모: 경찰 검문"),
            new NativeRule("UI", "intel_mentor_note_inspection_body", 97530854897401868L, " 정거장 보안대는 밀수품을 찾으려고 불시에 검문을 나와. 밀수품이 발각됐을 때 처벌 수위는 보안대 평판에 따라 달라져. 이벤트에 따라 가게가 검문받는 빈도도 바뀔 수 있어.\n\n 게다가 요원마다 검문하는 방식이 달라. 뇌물이 통하는 요원도 있고, 보관함을 전부 뒤지지는 않는 요원도 있지.", " 상층 구역 경찰은 밀수품을 찾으려고 불시에 검문을 나와. 밀수품이 발각됐을 때 처벌 수위는 경찰 평판에 따라 달라져. 이벤트에 따라 가게가 검문받는 빈도도 바뀔 수 있어.\n\n 게다가 요원마다 검문하는 방식이 달라. 뇌물이 통하는 요원도 있고, 보관함을 전부 뒤지지는 않는 요원도 있지."),
            new NativeRule("UI", "intel_mentor_note_labels_body", 97530854897401887L, " 어떤 물건은 라벨을 바꿔 붙일 수 있어. 예를 들어 위조 담배 한 상자에 정품 라벨을 붙여서 값을 올릴 수 있지.\n\n 조심해 — 노동자, 보안 요원, 하층 시민 대부분은 흔한 물건 사기 수법을 잘 알아. 사기를 치려다 실패하면 평판이 깎여.\n 폐품 수집꾼도 사기 수법은 잘 알지만, 진품 확인에 장비가 필요한 경우 그걸 들고 다니는 일은 드물어.\n 반면 관광객과 상층 시민은 대체로 이런 데 어두워.\n 하지만 언젠가는 결국 들통나기 마련이야.", " 어떤 물건은 라벨을 바꿔 붙일 수 있어. 예를 들어 위조 담배 한 상자에 정품 라벨을 붙여서 값을 올릴 수 있지.\n\n 조심해 — 노동자, 경찰관, 하층 시민 대부분은 흔한 물건 사기 수법을 잘 알아. 사기를 치려다 실패하면 평판이 깎여.\n 폐품 수집꾼도 사기 수법은 잘 알지만, 진품 확인에 장비가 필요한 경우 그걸 들고 다니는 일은 드물어.\n 반면 관광객과 상층 시민은 대체로 이런 데 어두워.\n 하지만 언젠가는 결국 들통나기 마련이야."),
            new NativeRule("UI", "ui_info_security_team", 126616720672342018L, "이 손님은 정거장 보안대 소속입니다. 장물이나 밀수품을 보여 주면 대가를 치를 수 있습니다.", "이 손님은 상층 구역 경찰 소속입니다. 장물이나 밀수품을 보여 주면 대가를 치를 수 있습니다."),
            new NativeRule("UI", "bargain_ui_blackmail_info", 133010627912056843L, "거래 조건을 더 좋게 해 주지 않으면 보안대에 신고하겠다고 이 손님을 협박합니다. 범죄자가 아닌 손님에게는 항상 실패합니다.", "거래 조건을 더 좋게 해 주지 않으면 경찰에 신고하겠다고 이 손님을 협박합니다. 범죄자가 아닌 손님에게는 항상 실패합니다."),
            new NativeRule("UI", "ui_exchange_signature1", 144625511191855105L, "의장 S.", "이사회"),
            new NativeRule("UI", "ui_exchange_signature2", 144625511191855106L, "지하 거래소 관리국", "비공개 거래소 이사회"),
            new NativeRule("UI", "ui_wild_favor", 172187061448392704L, "하층 구역 평판을 얻거나 조 와일드를 통해 해금한 야간 서비스를 이용하면 와일드의 호의가 오릅니다. 와일드의 호의는 와일드의 업그레이드를 구매할 때 우선적으로 소모됩니다.", "하층 구역 평판을 얻거나 카이 와일드를 통해 해금한 야간 서비스를 이용하면 와일드의 호의가 오릅니다. 와일드의 호의는 와일드의 업그레이드를 구매할 때 우선적으로 소모됩니다."),
            new NativeRule("UI", "ui_transit_dumping_ground", 181040779514134535L, "폐기장", "재활용장"),
            new NativeRule("NewGame", "fence_gear5", 73331030933504L, "청소부 지하 거래소 즉시 이용 가능", "청소부 비공개 거래소 즉시 이용 가능"),
        };
        private static BookRule[] BookRules() => new[]
        {
            new BookRule("ul_appraiser_guide_book", "84545e8c7f29b95a01f525868956cca21a2706cc090fdca1500c45d9a856ec65", new LabelRule("上层区藏品估价手册", "상층 구역 소장품 감정 안내서"), new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
                new LabelRule("Page 5", "페이지 5"),
                new LabelRule("Page 6", "페이지 6"),
            }),
            new BookRule("ul_auctioneer_guide", "eed9f5d3d46c6731e7e9d3ea63fcdd205c4b99b59c56c0ce91ead8ebc29bb6f0", new LabelRule("典藏私拍手册", "개인 경매 안내서"), new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
                new LabelRule("Page 5", "페이지 5"),
                new LabelRule("Page 6", "페이지 6"),
                new LabelRule("Page 7", "페이지 7"),
            }),
            new BookRule("ul_broker_guide", "ab36a10ed6bd259dd03c97b23f49a767c85eff5efcfaf83a656a4f797a78785e", new LabelRule("中间客行规手册", "중개인 실무 안내서"), new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
                new LabelRule("Page 5", "페이지 5"),
                new LabelRule("Page 6", "페이지 6"),
            }),
            new BookRule("ul_exp_guide", "f2f1014e454eec7ca8f397c9cdecdf5140c1fc813aaf0ba5ee64dde6863542a4", new LabelRule("探险家操作手册", "탐험가 조작 매뉴얼"), new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
                new LabelRule("Page 5", "페이지 5"),
                new LabelRule("Page 6", "페이지 6"),
                new LabelRule("Page 7", "페이지 7"),
                new LabelRule("Page 8", "페이지 8"),
                new LabelRule("Page 9", "페이지 9"),
                new LabelRule("Page 10", "페이지 10"),
                new LabelRule("Page 11", "페이지 11"),
                new LabelRule("Page 12", "페이지 12"),
                new LabelRule("Page 13", "페이지 13"),
                new LabelRule("Page 14", "페이지 14"),
                new LabelRule("Page 15", "페이지 15"),
                new LabelRule("Page 16", "페이지 16"),
            }),
            new BookRule("ul_newcomer_guide", "a135831f2f3a9c4199d3fcdeab38fefd67acdb922c90016defd3f444badbd490", new LabelRule("开店守则", "상점 운영 안내서"), new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
                new LabelRule("Page 5", "페이지 5"),
                new LabelRule("Page 6", "페이지 6"),
                new LabelRule("Page 7", "페이지 7"),
            }),
            new BookRule("ul_organ_guide", "bd823bf37edec949be0432c6a45cca1144b329c460710dbfab9dac43559c5da5", new LabelRule("解体要点", "해부 필수 안내서"), new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
                new LabelRule("Page 5", "페이지 5"),
                new LabelRule("Page 6", "페이지 6"),
                new LabelRule("Page 7", "페이지 7"),
            }),
            new BookRule("ul_perfume_guide", "f28027b519d9d9fb541310b8d5baad308b8ba05a1acf33e66c97653df70be036", new LabelRule("调香师手册", "조향사 안내서"), new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
                new LabelRule("Page 5", "페이지 5"),
                new LabelRule("Page 6", "페이지 6"),
                new LabelRule("Page 7", "페이지 7"),
                new LabelRule("Page 8", "페이지 8"),
                new LabelRule("Page 9", "페이지 9"),
                new LabelRule("Page 10", "페이지 10"),
            }),
            new BookRule("ul_readme", "c6ebbd9e0fca4934f1c4abddd2d65ab46c3cb79d3d83a1e5ea00a17583af5d49", null, new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
                new LabelRule("Page 5", "페이지 5"),
                new LabelRule("Page 6", "페이지 6"),
                new LabelRule("Page 7", "페이지 7"),
                new LabelRule("Page 8", "페이지 8"),
            }),
            new BookRule("ul_regular_roster", "fcd9c616bf4c3d64f81645290c2209be0678c9aeb4b6f98bf5f72ec540fb33cc", new LabelRule("熟客名册", "단골 명단"), new[]
            {
                new LabelRule("Page 1", "페이지 1"),
                new LabelRule("Page 2", "페이지 2"),
                new LabelRule("Page 3", "페이지 3"),
                new LabelRule("Page 4", "페이지 4"),
            }),
        };
    }
}
