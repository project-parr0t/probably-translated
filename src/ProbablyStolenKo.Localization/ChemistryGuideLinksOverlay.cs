using System;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace ProbablyStolenKo
{
    internal sealed class ChemistryGuideLinksOverlay
    {
        internal const string TargetModId = "vanilla_chem_ext";
        private Harmony _harmony;
        private LoadedMod _owner;
        private Action _register;
        private Func<bool> _registered;
        private bool _attemptedRefresh, _refreshSucceeded;
        private string _attemptedLocale;
        private static FieldInfo _chapter, _lineKey, _section, _patterns;
        private static Rule[] _rules;
        private static bool _reportedMismatch;

        internal void Apply(LoadedMod loaded)
        {
            if (_harmony != null) return;
            if (loaded == null || loaded.Manifest == null || loaded.Manifest.ID != TargetModId || loaded.Assembly == null)
                throw new ArgumentException("Chemistry guide overlay requires its owning mod.", nameof(loaded));
            var guide = loaded.Assembly.GetType("GuideBook", true);
            var target = guide.GetNestedType("LinkTarget", BindingFlags.Public | BindingFlags.NonPublic);
            // Current IL calls Object::.ctor and stores with stelem.ref: LinkTarget is a class.
            if (target == null || !target.IsClass || guide.Assembly.GetName().Name != "VanillaChemExt")
                throw new InvalidOperationException("Unsupported chemistry guide target type.");
            var method = guide.GetMethod("LinkTable", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                null, Type.EmptyTypes, null);
            if (method == null || method.ReturnType != target.MakeArrayType())
                throw new MissingMethodException("Expected static GuideBook.LinkTable(): LinkTarget[].");
            var harmony = new Harmony("probably-stolen-ko-localization.chemistry-guide-links");
            try
            {
                _chapter = Field(target, "Chapter", typeof(string));
                _lineKey = Field(target, "LineKey", typeof(string));
                _section = Field(target, "Section", typeof(int));
                _patterns = Field(target, "Patterns", typeof(string[]));
                _rules = CreateRules();
                var register = guide.GetMethod("Register", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    null, Type.EmptyTypes, null);
                var content = loaded.Assembly.GetType("Content", true);
                var registered = content.GetProperty("Registered", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true);
                if (register == null || register.ReturnType != typeof(void) || registered == null || registered.ReturnType != typeof(bool))
                    throw new InvalidOperationException("Unsupported chemistry registration contract.");
                _register = (Action)Delegate.CreateDelegate(typeof(Action), register);
                _registered = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), registered);
                _owner = loaded;
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(ChemistryGuideLinksOverlay), nameof(AfterLinkTable)));
                _harmony = harmony;
            }
            catch
            {
                try { harmony.UnpatchAll(harmony.Id); }
                finally { ClearInstance(); Clear(); }
                throw;
            }
        }

        // Parent first stops pending callbacks and restores its bindings/localization dictionaries.
        // Remove our hook BEFORE rebuilding original native text/patterns, even while locale is ko.
        internal void Restore()
        {
            try
            {
                if (_harmony == null) return;
                _harmony.UnpatchAll(_harmony.Id);
                _harmony = null;
                if (Ready() && PaperBookRegistry.Find(TargetModId, "vce_advanced_chemistry") != null)
                    Rebuild();
            }
            finally { _harmony = null; ClearInstance(); Clear(); }
        }

        // Parent calls only after native CSV/binding work has settled, including the first ready update.
        internal bool Refresh(string locale)
        {
            if (_harmony == null || _owner == null || !_owner.IsEnabled) return false;
            if (_attemptedRefresh && string.Equals(_attemptedLocale, locale, StringComparison.Ordinal))
                return _refreshSucceeded;
            if (!Ready()) return false;
            // An attempted failure is deliberately not retried every frame. A later locale transition can retry.
            _attemptedRefresh = true;
            _attemptedLocale = locale;
            _refreshSucceeded = Rebuild();
            return _refreshSucceeded;
        }


        private bool Ready() => _owner != null && _owner.IsEnabled && _owner.Manifest != null &&
            _owner.Manifest.ID == TargetModId && _registered != null && _registered();

        private bool Rebuild()
        {
            var before = PaperBookRegistry.Find(TargetModId, "vce_advanced_chemistry")?.data;
            try
            {
                // Register clones the blank starter and rebuilds from current Lines, not old rich text.
                _register();
                var after = PaperBookRegistry.Find(TargetModId, "vce_advanced_chemistry")?.data;
                if (after != null && !ReferenceEquals(before, after)) return true;
                UnityEngine.Debug.LogWarning("Korean chemistry guide refresh did not replace the registered book.");
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogWarning("Korean chemistry guide refresh failed: " + error.GetBaseException().Message);
            }
            return false;
        }

        private void ClearInstance()
        {
            _owner = null;
            _register = null;
            _registered = null;
            _attemptedRefresh = _refreshSucceeded = false;
            _attemptedLocale = null;
        }

        private static void Clear()
        {
            _chapter = _lineKey = _section = _patterns = null;
            _rules = null;
            _reportedMismatch = false;
        }

        private static FieldInfo Field(Type type, string name, Type valueType)
        {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            // Current native constructor initializes all four readonly instance fields.
            // Mono permits replacing Patterns via reflection; identity fields remain read-only here.
            if (field == null || field.FieldType != valueType || !field.IsAssembly || !field.IsInitOnly)
                throw new MissingFieldException(type.FullName, name);
            return field;
        }

        // Runs before AddLinks compiles Patterns. Never touch pages, Regexes, IDs or existing markup.
        private static void AfterLinkTable(object __result)
        {
            if (_rules == null || LocHelper.GetCurrentLocaleCode() != "ko") return;
            var table = __result as Array;
            if (table == null || table.Rank != 1 || table.Length != _rules.Length)
            {
                ReportMismatch();
                return;
            }
            for (var i = 0; i < _rules.Length; i++)
            {
                var rule = _rules[i];
                var entry = table.GetValue(i);
                var patterns = entry == null ? null : _patterns.GetValue(entry) as string[];
                if (entry == null || (string)_chapter.GetValue(entry) != rule.Chapter ||
                    (string)_lineKey.GetValue(entry) != rule.Line || (int)_section.GetValue(entry) != rule.Section ||
                    !rule.Accepts(patterns))
                {
                    ReportMismatch();
                    continue;
                }
                if (patterns.Length == rule.Original.Length + 1) continue;
                _patterns.SetValue(entry, rule.Augmented);
            }
        }

        private static void ReportMismatch()
        {
            if (_reportedMismatch) return;
            _reportedMismatch = true;
            UnityEngine.Debug.LogWarning("Korean chemistry guide links: unsupported target identity/patterns left unchanged.");
        }

        private sealed class Rule
        {
            internal readonly string Chapter, Line, Pattern;
            internal readonly int Section;
            internal readonly string[] Original, Augmented;
            internal Rule(string chapter, string line, int section, string name, string[] original, string pattern = null)
            {
                Chapter = chapter; Line = line; Section = section;
                Original = original; Pattern = pattern ?? Regex.Escape(name);
                Augmented = new string[original.Length + 1];
                Array.Copy(original, Augmented, original.Length);
                Augmented[original.Length] = Pattern;
            }
            internal bool Accepts(string[] patterns)
            {
                if (patterns == null || (patterns.Length != Original.Length && patterns.Length != Original.Length + 1)) return false;
                for (var i = 0; i < Original.Length; i++)
                    if (!string.Equals(patterns[i], Original[i], StringComparison.Ordinal)) return false;
                return patterns.Length == Original.Length || string.Equals(patterns[Original.Length], Pattern, StringComparison.Ordinal);
            }
        }

        // Original 32 reviewed records plus four exact current LinkTable index/tuple/pattern records.
        private static Rule[] CreateRules() => new[]
        {
                new Rule("making_notes_name", "making_2", 0, "아세트산 에틸", new[] { "乙酸乙酯", "ethyl acetate", "этилацетат\\w*", "acétate d['’]éthyle" }),
                new Rule("making_notes_name", "making_1", 0, "아세트산", new[] { "乙酸", "acetic acid", "уксусн\\w* кислот\\w*", "acide acétique" }),
                new Rule("hplc_manual_name", "hplc_guide_methanol", 0, "메탄올", new[] { "甲醇", "methanol", "метанол\\w*", "méthanol" }),
                new Rule("crackine_notes_name", "crackine_2", 0, "알칼로이드", new[] { "生物碱", "alkaloids?", "алкалоид\\w*", "alcaloïdes?" }),
                new Rule("crackine_notes_name", "crackine_2", 0, "크래카인 염산염 분말", new[] { "盐酸快克粉|快克粉", "crackine hydrochloride powder", "порош\\w* гидрохлорида крэкина", "poudre de chlorhydrate de crackine" }),
                new Rule("crackine_notes_name", "crackine_7", 0, "크래카인", new[] { "快克因", "crackine", "крэкин\\w*" }),
                new Rule("ore_notes_name", "ore_notes_base_1", 0, "방해석", new[] { "方解石", "calcite", "кальцит\\w*" }),
                new Rule("ore_notes_name", "ore_notes_base_2", 0, "생석회", new[] { "生石灰", "quicklime", "негаш\\w* извест\\w*", "chaux vive" }),
                new Rule("ore_notes_name", "ore_notes_acid_1", 0, "규사", new[] { "石英砂", "quartz sand", "кварцев\\w* пес\\w*", "sable de quartz" }),
                new Rule("ore_notes_name", "ore_notes_acid_2", 0, "물유리", new[] { "水玻璃", "water glass", "жидк\\w* стекл\\w*", "verre soluble" }),
                new Rule("lantern_notes_name", "lantern_2", 0, "캡사이신", new[] { "辣椒素", "capsaicin", "капсаицин\\w*", "capsaïcine" }),
                new Rule("lantern_notes_name", "lantern_5", 0, "할로의 등불", new[] { "空心灯", "hollow['’]s lanterns?", "фонар\\w* халоу", "lanternes? de hollow" }),
                new Rule("lantern_notes_name", "lantern_6", 0, "행동불능제", new[] { "失能剂", "incapacitants?", "средств\\w* подавления" }),
                new Rule("formula_name", null, 0, "드림 톡신", new[] { "梦魔菌毒素", "dream toxin", "токсин\\w* сновидений", "toxine onirique" }),
                new Rule("nc_notes_name", "nc_notes_1", 0, "핵분열 생성물", new[] { "裂变产物", "fission products?", "продукт\\w* деления", "produits? de fission" }),
                new Rule("nc_notes_name", "nc_notes_6", 0, "플루토늄", new[] { "钚", "plutonium", "плутони\\w*" }),
                new Rule("electrolysis_notes_name", "electrolysis_7", 0, "소금", new[] { "食盐", "salt", "сол(?:ь|и|ью|ей)", "sel" }),
                new Rule("electrolysis_notes_name", "electrolysis_7", 0, "암염 광석", new[] { "盐矿石", "rock salt ores?", "руд\\w* каменной соли", "minerais? de sel gemme" }),
                new Rule("electrolysis_notes_name", "electrolysis_8", 0, "전기분해 장치", new[] { "电解机", "electrolyzers?", "электролиз[её]р\\w*", "électrolyseurs?" }),
                new Rule("electrolysis_notes_name", "electrolysis_7", 0, "기체 용기", new[] { "空气罐", "(?:empty )?gas canisters?", "газов\\w* баллон\\w*", "bouteilles? de gaz" }, "(?:빈 )?기체 용기"),
                new Rule("electrolysis_notes_name", "electrolysis_2", 0, "수소 용기", new[] { "氢气罐", "hydrogen canisters?", "баллон\\w* с водородом", "bouteilles? d['’]hydrogène" }),
                new Rule("electrolysis_notes_name", "electrolysis_2", 0, "염소 용기", new[] { "氯气罐", "chlorine canisters?", "баллон\\w* с хлором", "bouteilles? de chlore" }),
                new Rule("electrolysis_notes_name", "electrolysis_3", 0, "수소·염소 혼합 기체 용기", new[] { "氢氯混合气罐|混合气罐", "mixed gas canisters?", "hydrogen-chlorine canisters?", "баллон\\w* со смешанным газом", "bouteilles? de gaz mélangé" }, "(?:수소·염소 )?혼합 기체 용기"),
                new Rule("electrolysis_notes_name", "electrolysis_4", 0, "염화수소 용기", new[] { "氯化氢罐", "hydrogen chloride canisters?", "баллон\\w* с хлороводородом", "bouteilles? de chlorure d['’]hydrogène" }),
                new Rule("explosives_notes_name", "explosives_1", 0, "일산화질소 용기", new[] { "一氧化氮罐", "nitric oxide canisters?", "баллон\\w* с оксидом азота", "bouteilles? de monoxyde d['’]azote" }),
                new Rule("explosives_notes_name", "explosives_2", 0, "질산", new[] { "硝酸", "nitric acid", "азотн\\w* кислот\\w*", "acide nitrique" }),
                new Rule("explosives_notes_name", "explosives_5", 0, "톨루엔", new[] { "甲苯", "toluene", "толуол\\w*", "toluène" }),
                new Rule("explosives_notes_name", "explosives_6", 0, "트리니트로톨루엔", new[] { "三硝基甲苯", "trinitrotoluene", "тринитротолуол\\w*", "trinitrotoluène" }),
                new Rule("explosives_notes_name", "explosives_10", 0, "다이너마이트", new[] { "炸药", "dynamite", "динамит\\w*" }),
                new Rule("explosives_notes_name", "explosives_11", 0, "니트로셀룰로스", new[] { "硝酸纤维素", "nitrocellulose", "нитроцеллюлоз\\w*" }),
                new Rule("explosives_notes_name", "explosives_12", 0, "탄약 재장전 프레스", new[] { "子弹复装机", "reloading press(?:es)?", "пресс\\w* для снаряжения патронов", "presses? de rechargement" }),
                new Rule("beer_notes_name", "beer_6", 0, "맥주통", new[] { "桶装啤酒", "beer kegs?", "пивн\\w* кег\\w*", "fûts? de bière" }),
                new Rule("artificial_meat_notes_name", "meat_notes_6", 1, "배양육", new[] { "人造肉", "cultured meat", "культивированн\\w* мяс\\w*", "viandes? cultivées?" }),
                new Rule("artificial_meat_notes_name", "meat_notes_4", 0, "동결 보존 바이알", new[] { "冻存管", "cryovials?", "криопробирк\\w*", "cryotubes?" }),
                new Rule("artificial_meat_notes_name", "meat_notes_4", 0, "세포 현탁액", new[] { "细胞悬液", "cell suspension", "клеточн\\w* суспензи\\w*", "suspension cellulaire" }),
                new Rule("hplc_manual_name", null, 0, "고성능 액체 크로마토그래프(HPLC)", new[] { "高效液相色谱仪|色谱仪", "HPLC", "ВЭЖХ-хроматограф\\w*|хроматограф\\w*", "CLHP" }, "(?:고성능 액체 )?크로마토그래프(?:\\(HPLC\\))?|(?<![A-Za-z0-9_])HPLC(?![A-Za-z0-9_])"),
        };
    }
}
