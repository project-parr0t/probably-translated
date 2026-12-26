# Build and continuation

## Current continuation point

`parr0t-continuation-state.json` is the machine-readable continuation contract for the current tracked release and commit. It pins artifact and source-tree digests, payload counts, generated binding counts, the supported game version, the Parr0t SDK, and the current release-checkpoint inventory.

`parr0t-release-checkpoint.json` retains release ID `local-r30` for SDK compatibility, but its source inventory now includes the directly reviewed 2026-11-18 target identities. The tracked runtime JSON and CSV files remain authoritative for runtime composition; the checkpoint supplies deterministic source/target fingerprints and must be updated together with those payloads rather than used to reconstruct them.

## 1.0.64 mod updates

This release adds support for 5 brand-new Steam Workshop mods and integrates incremental updates across tracked Workshop mods under base game `1.0.2.2`, using local OpenCodex `gpt-6.3-astra` (`reasoning_effort="high"`, `8,273 + 1,640 = 9,913` translated/reviewed items with 0 failures):
- New Workshop mods (5):
  - `Probably Nuclear` (`3831882679`) `v1.1`
  - `Gabrielle's Workshop` (`3830758908`, `chip_slot_expansion`) `v0.20.361`
  - `Truer Underlevels` (`3850578994`, `smart_sheriff`) `v1.0.3`
  - `Chemical Commissions` (`3841914295`, `workspace.chemical_commissions`) `v0.20.12`
  - `Probably Bartender: Mixology Expansion` (`3841828673`, `tank.nativebar`) `v0.2.1130` (with zero-capability `NativeBarOverlay.cs` using `DeepClone()` postfixes on `StoryboardText::Encounter/Resolve/Authored/Insertions`, `LocalizedText::Translate`, and `StoryboardVisitInsertions::Apply` / `ModDialogue::Create`; `7,361` `display_replacements`)
- Updated Workshop mods:
  - `Upper Levels: Probably DLC` (`3838944803`) `v0.9.42.0 → v0.9.43.0` (`+809` CSV keys to `14,686`, `UpperLanguageOverlay.cs` DLL SHA-256 `85094a2b9578234f9eb0148c3f5522769ba9a8fdd92f3525931adbe1e2f56a04`, updated `ul_auctioneer_guide` Page 1..7 and `ul_exp_guide` Page 1..16 hashes)
  - `Vanilla Food Expansion` (`3830798369`) `v0.3.10 → v0.3.24` (`+106` medical CSV keys to `352`, `MedicalText|Get` + `NpcCardItems` + medical debug labels, `entry_count` `481`)
  - `Probably Stolen: Claims & Uprisings` (`3841509159`) `v1.25.1 → v1.25.5` (`+101` XML keys across 7 files, `178` XML files / `6,557` keys, FastWey Spanish credit in manifest description)
  - `Probably Smokers` (`3847469289`) `v0.6.34 → v0.6.36` (`+3` `BuildHitechRoller`, `+147` `Loc|T` entries from `en.csv`, `+2` `Patch_HumidorTooltip|Prefix` fragments, `entry_count` `643`)
  - `Smart Inventory Arrange` (`3829206666`) `v3.17.89 → v3.17.90` (remapped 6 `SettingsRuntime+<>c|<Initialize>b__92_{2,3,5,6,14,22}` → `b__94_{2,3,5,6,14,22}` lambdas)
  - `Perks: Probably Fun` (`3834226532`) `v0.9.977 → v0.9.1009` (`+10` / changed `dsp_no_trash_description` / `-9` CSV keys to `662`)
  - `Fence Career Expansion` (`3833407098`) `v1.0.1007 → v1.0.1037` (`+7` CSV keys to `1,938`)
  - `Unbox Moment` (`3830643693`) `v1.5.4 → v1.5.5`, `Tobacco Expansion` (`3832840208`) `v0.5.4.4 → v0.5.4.7`, `GoFishing` (`3829110153`) `v2.8.1 → v2.8.2`, `Pen's Pipette` (`3829409725`) `v1.2.6 → v1.2.7`, `Brewing Expansion` (`3829730904`) `v3.6.8.8 → v3.6.8.9`, `AI Emporium` (`3832941698`) `v1.3.98 → v1.3.99`, `Station Events` (`3833966506`) `v1.6.0 → v1.6.1`, `Storage Bay Appearance` (`3837983447`) `v1.2.9 → v1.2.10`

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `48e982a8767c049f7db82f777f220e186e65cae539405879efe3d89f895cf3ac`) with zero build warnings or errors: `GeneratedManagedBindings.cs` (`routes=2252 bindings=1422 static_patches=1422 unsupported=0 refresh=7`), `HarmonyCompatibility` (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`, `workshop=34784`, `managed_targets=50`, `managed=39493`, `upper-joe-card=ok`), `SmokersStartup` (live `ProbablySmokers 0.6.36`), `audit_workshop_coverage.py` (`missing=0`), `managed_source_guard.py` (`installed=48 absent_optional=2`), and Claims XML parity (`178` files / `6,557` keys, `bom=0 crlf=0`). User-verified local test (`Player.log` `2026-12-27 03:42:52`) confirmed `Probably Translated v1.0.64` initialized (`running=True`, `trust=Updated`, `caps=none`, `work=225/225`; the expected `1.0.2.2` trust-layer catch on `ModUIManager.LoadErrorLine` is logged safely without failing load). `<Capabilities />` remains empty.

## 1.0.63 mod updates

This release supports base game `1.0.2.2` (`manifest.xml` `<GameVersions>` includes `1.0.2`), integrates 13 Steam Workshop mod updates, and fixes Korean glyph rendering and missing options strings in `Real Time Clock` (`3833083602` `v1.6.0`), using local OpenCodex `gpt-6.3-astra` (`reasoning.effort="high"`, `6,231` translated/reviewed items: `6,224` mod-update items + `7` Real Time Clock options strings, with 0 failures):
- `Upper Levels: Probably DLC` (`3838944803`) `v0.9.41.1 → v0.9.42.0`: `+1,492` root CSV and `+3,294` Explorer CSV keys, removed `57` stale `brokerguide.p7..14` keys (`13,845`), updated manifest description (8 professions), and updated `UpperLanguageOverlay.cs` (DLL SHA-256 `12acca146e21926081677695157ee1ea1b914f3f001f8e089f25b8f70102102c`, 6-page `ul_broker_guide`, 8-page `ul_exp_guide` `"탐험가 조작 매뉴얼"`, and `Expedition.Lexicon::T` Prefix via `ProbablyStolenKoBridge.cs`).
- `Probably Stolen: Claims & Uprisings` (`3841509159`) `v1.24.2 → v1.25.1`: `+670` XML keys across 5 new files (`VanillaStoryPrestige.xml`, `VanillaRecruits.xml`, `VanillaStoryTraits.xml`, `StartingPerks.xml`, `VanillaStoryRecruits.xml`) and updated files (`177` XML files / `6,179` keys), updated `ClaimsDisplayOverlay.cs` shifted lambdas (`<ReportReturn>b__289_0`, `<StartBattle>b__116_4`), and remapped 3 managed routes (`DisplayClass10_0→11_0` ×2, `<EnsureSteps>d__32→d__40`).
- `Fence Career Expansion` (`3833407098`) `v1.0.934 → v1.0.1007`: `+342/-1` CSV keys (`1,907`), removed 33 CSV-migrated `JewelHeist`/`DrawRoomTalk` managed routes, and remapped `RentArc|BuildEndLine → Open`.
- `Probably Mined / Charles Chemistry` (`3838151650`) `v0.4.0 → v0.5.0`: `+5` CSV keys (`76`), `+202` `ModText|Get` managed entries (`1,365`), and updated manifest description.
- `Station Events` (`3833966506`) `v1.5.1 → v1.6.0`: `+133/-1` entries (`558`), fixed `argument_index=0` routing by merging keys into `result_by_arguments` (`"ko|"` prefix).
- `Perks: Probably Fun` (`3834226532`) `v0.9.942 → v0.9.977`: `+39/-1` CSV keys (`649`).
- `Probably Smokers` (`3847469289`) `v0.6.32 → v0.6.34`: `+33` `Loc|T` entries (`487`), remapped `VossStory+<>c__DisplayClass80_0 → 81_0`.
- `GoFishing` (`3829110153`) `v2.7.2 → v2.8.1` & `Fishing Cuisine Expansion` (`3830031787`) `v2.1.3 → v2.1.4`: migrated `659` reviewed keys and added `5` new keys (`4,890`), removed obsolete `RefreshDetails` route, and updated manifest descriptions.
- `Vanilla Chemistry Expansion` (`3832077837`) `v1.12.0`: `+1` CSV key (`hose_fed_by_rate`, `931`), remapped 3 managed routes to `VanillaChemExt.*`.
- `Unbox Moment` (`3830643693`) `v1.5.4`, `AI Emporium` (`3832941698`) `v1.3.98`, and `CS Weapon Expansion` (`3834110482`) `v0.5.54`: verified and source hashes re-pinned.
- `Real Time Clock` (`3833083602`) `v1.6.0`: added `loading-ui/clock-ko-glyphs.json` (`tools/render_clock_glyphs.py`, `151` Hangul glyphs), patched `ClockDisplayOverlay.cs` via Harmony Postfix on `GlyphData::Read(BinaryReader)` + `ModReflect.New` to extend `_small` glyph table (`313` glyphs), and added `7` missing options/language strings (`43` total entries).

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `530131e14b4417afca2041e4de528c22155d93b5a7fa36a515ba45a90827d625`) with zero build warnings or errors: `GeneratedManagedBindings.cs` (`routes=1913 bindings=1136 static_patches=1136 unsupported=0 refresh=7`), `HarmonyCompatibility` under game `1.0.2.2` (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`, `workshop=31452`, `managed_targets=45`, `managed=34168`), `SmokersStartup` (live `ProbablySmokers 0.6.34`), `ClockRuntimeTest` (`clock-runtime-proof=ok chars=313 restored=162 duration=10분 pixels=2417`), `audit_workshop_coverage.py` (`missing=0`), `managed_source_guard.py` (`installed=43 absent_optional=2`), and Claims XML parity (`177` files / `6,179` keys). User-verified local test (`Player.log` `2026-12-24 07:00:22`) confirmed `Probably Translated v1.0.63` and `Real Time Clock v1.6.0` initialized with zero clock overlay errors (the `1.0.2.2` trust-layer catch on `ModUIManager.LoadErrorLine` is logged safely without failing load). `<Capabilities />` remains empty.

## 1.0.62 mod updates

This release integrates 17 Steam Workshop mod updates under base game `1.0.1.5` (unchanged), using local OpenCodex `gpt-6.3-astra` (`reasoning.effort="high"`, `2,048` translated/reviewed items across `1,753 + 295` batches with 0 failures):
- `Probably Stolen: Claims & Uprisings` (`3841509159`) `v1.21.15 → v1.24.2`: `+1,120` XML keys across 20 new files and updated files (`172` XML files / `5,509` keys), removed 38 migrated routes and 10 obsolete entries, updated `RoomProductionFeedbackRegression`, `AliceDegradedCopies::get_DisplayPrefix`, and `ClaimsDisplayOverlay.cs` (7 shifted lambdas including `<ReportReturn>b__285_0` & `<StartBattle>b__112_4`, `TraitMarkers` `count != 5`, neutral pronouns).
- `Upper Levels: Probably DLC` (`3838944803`) `v0.9.40.3 → v0.9.41.1`: `+458` CSV keys (`9,116`), updated `UpperLanguageOverlay.cs` DLL SHA-256 (`e2f7a151e04e5f953cbbf9dd8db7f03656e540bfbddd56899be7cd2f0612f996`) and `ul_auctioneer_guide`/`ul_broker_guide` hashes.
- `Perks: Probably Fun` (`3834226532`) `v0.9.904 → v0.9.942`: `+358` CSV keys (`611`).
- `Vanilla Overhaul - Gunsmith` (`3834619049`) `v3.0.2 → v3.0.3`: `+35` CSV keys (`1,079`), updated Route #50 FR1-ES managed text (`850`).
- `Fence Career Expansion` (`3833407098`) `v1.0.866 → v1.0.934`: `+29` CSV keys (`1,566`), removed obsolete `JewelHeist::Open` route.
- `Vanilla Chemistry Expansion` (`3832077837`) `v1.12.0`: `+19` CSV keys (`930`), rebuilt DLL digest re-pinned.
- `AI Emporium` (`3832941698`) `v1.3.94 → v1.3.97`: `+6` CSV keys (`2,670`).
- `Visible Item Durability` (`3831464547`) `v0.2.19 → v0.2.23`: `+6` managed literals including `DisplaySettings::WearSectionLabel` (`18`).
- `Dr Jojo's Containers` (`3837147782`) `v1.0e → v1.0g`: added `containers_plus` managed target (`ManagedLiteralCatalog.ExpectedTargets = 45`, `manifest.xml` prerequisite, `+5` config literals).
- `Duoji's Hotkey Manager` (`3829508405`) `v1.2.3 → v1.2.4`: removed 12 obsolete managed entries and added 4 updated entries (`196`).
- `Better Water Trading / AquaSense` (`3828878417`) `v1.13.2 → v1.13.3`: `+2` managed literals and manifest description update.
- `GoFishing` (`3829110153`) `v2.7.1 → v2.7.2` (route #10 `Shutdown → RefreshDetails`), `Probably Helpful` (`3838230589`) `v1.0a → v1.1b` (removed obsolete `AddPanelModules` route), `Probably Smokers` (`3847469289`) `v0.6.31 → v0.6.32`, `Holographic Trading Panel` (`3837476079`) `v1.3.3 → v1.3.5`, `Station Events` (`3833966506`) `v1.5.0 → v1.5.1`, and `Fishing Cuisine Expansion` (`3830031787`) `v2.1.2 → v2.1.3` (source hashes re-pinned).

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `4135e75b3bedded9486610e00b9ba7a70ad1a680ffcaefb151d741bf05cee89a`) with zero build warnings or errors: `GeneratedManagedBindings.cs` (`routes=1946 bindings=1169 static_patches=1169 unsupported=0 refresh=7`), `HarmonyCompatibility` under game `1.0.1.5` and Harmony `2.4.2.0` (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`, `constructor-compatibility=ok`, `managed-display-debug-projection=ok`, `runtime-catalogs=ok workshop=25674 managed_targets=45`, `scanner-formatting=ok`, `upper-joe-card=ok`), `SmokersStartup`, `audit_workshop_coverage.py` (`workshop-coverage=ok missing=0`), `managed_source_guard.py` (`managed-source-guard=ok installed=43 absent_optional=2`), and Claims XML parity across `Languages/Korean` (`172` XML files / `5,509` keys). User-verified local test `Player.log` confirmed clean startup (`work=223/223`, `skipped=0`, zero errors). `<Capabilities />` remains empty.

## 1.0.61 mod updates

This release integrates nine Steam Workshop mod updates under base game `1.0.1.5` (unchanged), using local OpenCodex `gpt-6.3-astra` (`reasoning.effort="high"`, `2,337 / 2,337` translated/reviewed items with 0 failures and voice/glossary alignment):
- `Upper Levels: Probably DLC` (`3838944803`) `v0.9.37.1 → v0.9.40.3`: `+1,961` new CSV keys (`broker.*`, `act4.*`, `brokerguide.*`, `navy.*`, `perfume.*`, etc.) reviewed/translated to `8,658`, updated manifest description (`7 / 8` professions including `중개인`), and updated `UpperLanguageOverlay.cs` (`UpperLevels.dll` pinned SHA-256 `85210a3c10a2bc73169d65158baf5f237938aabf63eff343edfa77280e1a6268`, updated `ul_readme.json` hash + `Page 3`, added `ul_broker_guide.json` `"중개인 실무 안내서"` `Page 1..14`).
- `Probably a Farm Story` (`3832249311`) `v2.3.8 → v2.3.11`: remapped `38` shifted `AgriExpansion.AgriFarm` lambda routes, updated both changed `AgriFarmHandbookText|.cctor` & `AgriFarmHandbook|T` paragraphs (Tier V salvage packs + reactor power output upgrade), added `AgriFarm|Integrate` / `AgriFarm|T` / `AgriExpansion.*|T` entries (`+20`), added `26` new routes (`+183` entries) covering the Flower Spirit (`꽃요괴` / `카자미 유카`) companion UI and dialogue (`Flower*`, `FlowerView*`), and updated manifest description.
- `Station Events` (`3833966506`) `v1.4.1 → v1.5.0`: added `+136` new `StationEvents.TranslationCatalog|Get` (`result_by_argument`) entries and removed `2` unused stale keys (`426` total target entries).
- `Fence Career Expansion` (`3833407098`) `v1.0.817 → v1.0.866`: `+66` CSV entries (`bg_bh_*`, `bg_drjackson_*`, `bg_item_*`, `bg_cfg_dev_*`, `He refuses this one.`) reviewed/translated to `1,537` (`workshop=24769`, `WorkshopPayloadCatalog.ExpectedEntries=24769`).
- `VA-11 Hall-A Fan MOD` (`3831732004`) `v2.1.9 → v2.1.10`: `+6` `client_collab_aura_*` CSV entries to `310`.
- `Pen's Pipette` (`3829409725`) `v1.2.3 → v1.2.6`: `+2` `hydra_stage_alcohol_*` (`드림 캡`, `커피 매시`) CSV entries to `175`.
- `Perks: Probably Fun` (`3834226532`) `v0.9.889 → v0.9.904`: `+8` CSV entries (`4` new Jackie/landfill keys + `4` unquoted-comma truncated native descriptions repaired) to `253`.
- `Smart Inventory Arrange` (`3829206666`) `v3.17.85 → v3.17.89`: updated changed Russian `ReleaseNotice|Text` key in `managed-ko-runtime.json`.
- `Probably Stolen: Claims & Uprisings` (`3841509159`) `v1.21.14 → v1.21.15`: source assembly SHA-256 re-pinned with zero XML gaps.

Additionally, after diagnosing `Authority082.xml` register/repetition regressions from `1.0.60`, global localization audit rules (`~/.gemini/config/rules/localization-dialogue-audit.md`, `domain_audits.md`, `KOREAN-LOCALIZATION.md`, `npc-dialogue-audit-directives.md`) were installed (forbidding unapproved heuristics/length cutoffs, forbidding substring-guessed speaker hints, enforcing unbroken full-scene siblings, all-category register-shift detection, adjacent-line repetition guards, and `version="1.0"` XML declaration preservation) and all `7,985` items modified in `1.0.60` were re-audited in full-scene context via `gpt-6.3-astra:high`: `KEEP=6,127`, `REVERT=117`, `FIX=1,741` (`csv_changed=1,224`, `xml_changed=118`, `xml_headers_restored=36`, `managed_changed=617`, restoring `Authority082.xml` `SecurityAuthorityMerchantArrest` / `Shootout` to `하십시오체` without consecutive repetition and keeping user-confirmed `Pipette` `환각 성분 제거`).

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `85210a3c10a2bc73169d65158baf5f237938aabf63eff343edfa77280e1a6268`) with zero build warnings or errors: `GeneratedManagedBindings.cs` (`routes=1984 bindings=1199 static_patches=1199 unsupported=0 refresh=7`), `HarmonyCompatibility` under game `1.0.1.5` and Harmony `2.4.2.0` (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`, `constructor-compatibility=ok`, `managed-display-debug-projection=ok`, `runtime-catalogs=ok workshop=24769 managed_targets=44`, `scanner-formatting=ok`, `upper-joe-card=ok`), `SmokersStartup` against live `ProbablySmokers 0.6.31`, `audit_workshop_coverage.py` (`workshop-coverage=ok missing=0`), `managed_source_guard.py` (`managed-source-guard=ok installed=42 absent_optional=2`), `validate_continuation.py`, and Claims XML parity across `Languages/Korean` (`152` XML files / `4,389` keys with `0` missing keys and `0` single-quoted headers). User-verified local test `Player.log` confirmed clean startup (`v1.0.61`, `running=True`, `trust=Match`, `caps=none`, `work=214/214`). `<Capabilities />` remains empty.

## 1.0.60 full Astra dialogue review and mod updates

This release applies a full `gpt-6.3-astra` (`reasoning.effort="high"`) dialogue quality review across all pure dialogue, story, choice, phone, letter, and event entries (`459 / 459` packets, `17,485` items reviewed against `KOREAN-LOCALIZATION.md`, `canonical-npc-voice-matrix.json`, and `npc-dialogue-audit-directives.md`). After automated placeholder, newline, whitespace, protected-contract, and conflict guards, `7,985` verified improvements plus `Pen's Pipette` De-dreaming (`환각 성분 제거`, 3 rows) refinements are applied (`4,905` Workshop CSV rows changed, `3,031` `managed-ko-runtime.json` slots including `xiaowo_kitchen_business.native_korean`, and `573` Claims XML entries; `431` entries held/guarded without forced overwrite). `GeneratedManagedBindings.cs` is regenerated cleanly (`routes=1958 bindings=1198 static_patches=1198 unsupported=0 refresh=7`). It also integrates `AI Emporium 1.3.94` (`+34` hydroponics/water UI keys translated via `gpt-6.3-astra:high`, `workshop=22726`, `WorkshopPayloadCatalog.ExpectedEntries=22726`), `Perks: Probably Fun 0.9.889`, `Smart Inventory Arrange 3.17.85`, and `Fence Career Expansion 1.0.817` (`README.md` updated). `<Capabilities />` remains empty.

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `85210a3c10a2bc73169d65158baf5f237938aabf63eff343edfa77280e1a6268`) with zero build warnings or errors: `verify-npc-translation-integrity.py` (`csv_changed=4905 csv_added=34 managed_changed=2929 managed_added=0 keys_unique=true existing_keys_preserved=true tokens_preserved=true`), `HarmonyCompatibility` under game `1.0.1.5` and Harmony `2.4.2.0` (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`, `constructor-compatibility=ok`, `managed-display-debug-projection=ok patched=AddEntryButton,ApplySearch`, `runtime-catalogs=ok workshop=22726 managed_targets=44`, `scanner-formatting=ok`, `upper-joe-card=ok`), `SmokersStartup` against live `ProbablySmokers 0.6.31` (`native-lighter-translation=ok`, `smokers-startup=ok`), `audit_workshop_coverage.py` (`workshop-coverage=ok missing=0`), `managed_source_guard.py` (`managed-source-guard=ok installed=42 absent_optional=2`), and Claims XML parity (`files=152 keys=4389 missing_files=0 missing_keys=0 extra_keys=0`). No game launch by the assistant or in-game visual proof is claimed; Steam Workshop release publication is pending user authorization.

## 1.0.59 hotfix and mod updates

This release fixes `ManagedDisplayOverlay.InstallDebugProjection` for game `1.0.1.5` (`CustomUIDebugPanel.AddEntryButton`, retaining `BuildCategoryColumn` fallback for `0.46D`/`1.0.0`), resolving the full `RollbackTarget` regression on all `display_literal_overlay: true` targets (`agri_expansion` / `Probably a Farm Story`, `DeepSpaceClinic_InventoryTest`, `charles_chemistry_items`), and fixes `WorkshopPayloadCatalog.ExpectedEntries` (`22691 → 22692`). It adds both `CheckManagedDisplayDebugProjection` and `CheckRuntimeCatalogs` (`workshop=22692`, `managed_targets=44`) regression checks to `tests/HarmonyCompatibility/Program.cs`, and integrates updated Workshop payloads and managed bindings across `Storage Bay Appearance 1.2.9` (`category_junker`, translated via local OpenCodex `gpt-6.3-astra:high`), `Claims & Uprisings 1.21.14` (`ClaimsDisplayOverlay.cs` `RoomPanels` `ShowRankPicker` lambdas `68 → 69` and `AbyssRun` `<TickTestChest>b__90_0/1 → b__92_0/1`), `Smart Inventory Arrange 3.17.84`, and `Vanilla Chemistry Expansion 1.12.0` (`README.md` updated). `<Capabilities />` remains empty.

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `85210a3c10a2bc73169d65158baf5f237938aabf63eff343edfa77280e1a6268`) with zero build warnings or errors: `HarmonyCompatibility` under game `1.0.1.5` and Harmony `2.4.2.0` (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`, `constructor-compatibility=ok`, `managed-display-debug-projection=ok patched=AddEntryButton,ApplySearch`, `runtime-catalogs=ok workshop=22692 managed_targets=44`, `scanner-formatting=ok`, `upper-joe-card=ok`), `SmokersStartup` against live `ProbablySmokers 0.6.31` (`native-lighter-translation=ok`, `smokers-startup=ok`), `audit_workshop_coverage.py` (`workshop-coverage=ok missing=0`, `sfi.storageappearance` `72`), `managed_source_guard.py` (`managed-source-guard=ok installed=42 absent_optional=2`), and `GeneratedManagedBindings.cs` (`routes=1958 bindings=1177 static_patches=1177 unsupported=0 refresh=7`, `managed=33800`, `workshop=22692`). No game launch by the assistant or in-game visual proof is claimed; Steam Workshop release publication is pending user authorization.

## 1.0.58 mod updates

This release updates `manifest.xml` `<GameVersions>` to `0.46D`, `1.0.0`, and `1.0.1` for game `1.0.1.5` compatibility and integrates updated Workshop CSVs, Claims XML, C# display overlays, and managed runtime bindings across `Perks: Probably Fun 0.9.885` (`ModConfigDisplayOverlay.cs` internal-save header, `PerksDialogueContextOverlay.cs` `FormerAssistant.BuildDialog` `Ldfld` fix, shifted `ModOptions` lambdas and removed `dsp_option_share_cigarette_menu_off`, `PerkPresets` `DisplayClass43_0`, `SaveSlot`/`DeleteSlot` storage-unavailable toasts, manifest description for 102 perks, and +56/59 CSV entries to 245), `Claims & Uprisings 1.21.13` (152 Korean XML files / 4,389 keys including 13 `yexiaoyang.mechshop.recovery.*` keys in `MechFactoryUpdate.xml`, 4 shifted `ClaimsDisplayOverlay` lambdas, migrated broken routes, and IL-verified safe hardcoded display/dialogue routes), `Probably a Farm Story 2.3.8` (31 shifted lambdas, `AgriTrade|SalesPage`→`RefreshSalesView` split, updated Plasma descriptions, and +154 `AgriExpansion.*|T` entries), `Gun Mod Tarkov 1.7.3` (7 shifted `GunBenchView` lambdas and `BuildNightRunBar`/`BuildNightRunPanelEx`/`NightRunText|Tmpl`/`NightRunText|KindName`/`NightRunApi|ExternalMods`), `Probably Smokers 0.6.31` (`CollectionBookUI` paging & album layout option + updated Dream/Nightmare chip descriptions), `Smart Inventory Arrange 3.17.83` (shifted `UnifiedSettingsGui` `<DrawRuleRows>b__0` lambda `DisplayClass98_0 → DisplayClass99_0`), `Upper Levels 0.9.37.1` (pinned DLL digest, `ul_auctioneer_guide` Page 5 + hash, and `auc.side.on_counter`), `GoFishing 2.7.1` (+207/-2 CSV keys to 4,226), `Pen's Pipette 1.2.3` (+26 CSV keys and `<VersionBuilds>` root-DLL disambiguation in `tools/managed_source_guard.py`), `Fence Career Expansion 1.0.814` (+122 deduplicated CSV keys to 1,471), `AI Emporium 1.3.93` (+18 CSV keys), `Fishing Cuisine Expansion 2.1.2` (+5/-5 CSV keys), `Disaster Day 2.0.5` (+3 CSV keys), `VA-11 Hall-A` (`Mercury Blast - $250`), plus version-only updates in `README.md`.

Translations and linguistic reviews were generated offline through local OpenCodex `gpt-6.3-astra` (high) using `KOREAN-LOCALIZATION.md`, without external machine translation, network content, or Smokers image hooks. `<Capabilities />` remains empty.

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `85210a3c10a2bc73169d65158baf5f237938aabf63eff343edfa77280e1a6268`) with zero build warnings or errors: `HarmonyCompatibility` under game `1.0.1.5` and Harmony `2.4.2.0` (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`, `constructor-compatibility=ok`), `SmokersStartup` against live `ProbablySmokers 0.6.31`, `audit_workshop_coverage.py` (`missing=0`, `stale=0`), `managed_source_guard.py` (`installed=42 absent_optional=2`), Claims XML (`files=152 keys=4389 missing=0 extra=0`), and `GeneratedManagedBindings.cs` (`routes=1958 bindings=1177 static_patches=1177 unsupported=0 refresh=7`, `managed=33800`, `workshop=22691`). No game launch by the assistant, Steam API verification during offline proof, or full in-game visual proof is claimed; Steam Workshop game-version compatibility is managed separately by the owner.

## 1.0.57 mod updates

This release integrates updated Workshop CSVs, Claims XML, C# display overlays, and managed runtime bindings across `Upper Levels: Probably DLC 0.9.37.0` (+549 CSV keys to 6,696, updated manifest description, `AuctionUI` route cleanup/additions, and pinned `UpperLanguageOverlay.cs` DLL digest `a3aadbe49405a9a0ba4ac1a64513654f6f8f8f04e46bd77be5c9df7b5a47b277`), `Claims & Uprisings 1.18.6` (132 XML files / 3,744 keys including `ShipScrap.xml` and `StarRecycling.xml`, plus two `StarCatalog|.cctor` entries), `Probably Smokers 0.6.13` (shifted `VossStory` lambda `DisplayClass76_0 → DisplayClass80_0`, Loose Cigarette Case and High-Tech Shrink Wrapper strings, updated rolling-paper descriptions, and 8 `SmokersDisplayOverlay.Data.cs` entries), `Smart Inventory Arrange 3.17.81` (cleaned obsolete getters, migrated `DrawFixedPage` entries, and added F6 UI/scope/feedback strings), `Perks: Probably Fun 0.9.851` (removed 34 stale `dsp_wild_lover_*` CSV keys, upserted 13 CSV keys to 189 overlay entries, refreshed managed entries for `0.9.848`, and verified the `0.9.848 → 0.9.851` delta as a `BulkRecharge` diagnostic/patch-attribute code-only refactor with unchanged CSVs and routes), `Vanilla Chemistry Expansion 1.12.0` (+6 CSV keys to 911), `Gun Mod Tarkov 1.7.2` (migrated 7 shifted lambda routes and added `BuildNightRunOverlayEx` labels), `AI Emporium 1.3.88`, `Fence Career Expansion 1.0.718`, `CS Weapon Expansion 0.5.53`, and `Korean Translation 1.0.13`.

Translations and linguistic reviews were generated offline through local OpenCodex `gpt-6.2-astra` (high) using `KOREAN-LOCALIZATION.md`, without external machine translation, network content, or Smokers image hooks. `<Capabilities />` remains empty.

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `85210a3c10a2bc73169d65158baf5f237938aabf63eff343edfa77280e1a6268`) with zero build warnings or errors: `HarmonyCompatibility` under game Harmony `2.4.2.0` and HarmonyX (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`), `SmokersStartup` against live `ProbablySmokers 0.6.13`, `audit_workshop_coverage.py` (`missing=0`), `managed_source_guard.py` (`installed=42 absent_optional=2`), Claims XML (`files=132 keys=3744`), and `GeneratedManagedBindings.cs` (`routes=1914 bindings=1135 static_patches=1135 unsupported=0 refresh=7`, `managed=33493`, `workshop=22260`). No game launch by the assistant, Steam API verification during offline proof, or full in-game visual proof is claimed; Steam Workshop game-version compatibility is managed separately by the owner.

## 1.0.56 mod updates

This release integrates updated Workshop CSVs, Claims XML, C# display overlays, and managed runtime bindings across `Probably Smokers 0.6.6` (Voss story, 7-page `tobacco_guide`, 3-page `tobacco_notes`, hydroponic tobacco plant/roller/farmer translations, and the eight-argument `Officials.MakeClient` signature fix), `Claims & Uprisings 1.18.1` (130 XML files / 3,718 keys plus six shifted lambda names in `ClaimsDisplayOverlay`), `Vanilla Chemistry Expansion 1.12.0`, `Pen's Pipette 1.2.1`, `Upper Levels 0.9.34.4` (including `ul_perfume_guide.json` page 10), `Fence Career Expansion 1.0.705`, `AI Emporium 1.3.86`, `Perks: Probably Fun 0.9.817`, `Smart Inventory Arrange 3.17.79`, `Gunsmith Expansion 3.0.2`, and `GoFishing 2.6.3`.

Translations and linguistic reviews were generated offline through local OpenCodex `gpt-6-luna` (medium) and `gpt-6.2-astra` (high) using `KOREAN-LOCALIZATION.md`, without external machine translation, network content, or Smokers image hooks. `<Capabilities />` remains empty.

Offline verification passed on the built artifact (`ProbablyStolenKo.Localization.dll`, SHA-256 `85210a3c10a2bc73169d65158baf5f237938aabf63eff343edfa77280e1a6268`) with zero build warnings or errors: `HarmonyCompatibility` under game Harmony `2.4.2.0` and HarmonyX (`default-permission-scan=ok capabilities=0 hard-flags=0 pending=0 deprecated=0 refused=false`), `SmokersStartup` against live `ProbablySmokers 0.6.6` (`native-lighter-translation=ok`, `smokers-startup=ok`), `audit_workshop_coverage.py` (`missing=0`), `managed_source_guard.py` (`installed=42 absent_optional=2`), Claims XML (`files=130 keys=3718 missing=0 extra=0`), six valid `BookJson` entries, and `GeneratedManagedBindings.cs` (`routes=1889 bindings=1111 static_patches=1111 unsupported=0 refresh=7`, `managed=33368`, `workshop=21727`). No game launch, Steam API initialization during offline proof, or in-game visual proof is claimed; Steam Workshop game-version compatibility is managed separately by the owner.

## 1.0.55 public-branch version selection

The client log explicitly changed this item from the latest server content to an `author snapshot`. The installed manifest `2494446745688002414` contains version 1.0.22, while the latest uploaded manifest is `7955083380085917966`. The last of six registered `public`/`public` snapshots still selected the older manifest, so a successful download returned the older version. Adding `game_branch_min` and `game_branch_max` to the 1.0.55 SteamCMD VDF did not register the latest snapshot and is not a verified fix. The owner subsequently saved public compatibility on the latest 1.0.55 change-history entry; a fresh native query then returned seven supported snapshots. No game branch was switched and no Workshop cache was manually rewritten.

The independently inspected Perks 0.9.804 code-only delta is now eligible for its own new-release source pin; its EN/ZH/KO files and translation consumers are unchanged. Do not rewrite the already published 1.0.54 package or its preserved source snapshot.

## 1.0.54 chemistry update

Vanilla Chemistry Expansion 1.11.1 changed again after the 1.0.53 package was published. The current DLL is compared with the preserved 1.0.53 source binary, not merely rebound to a new digest. The user explicitly selected `opencodex/gpt-6.1-sol:high` for this additional wave after the previously assigned Astra model was unavailable; no external translation or network content is used.

The Korean CSV adds the seed-stock feature label and HPLC methanol-consumption setting/help, and updates the seed-stock sale restriction and the single-use cryovial appendix. The adjacent cultivation instruction is corrected against the actual empty-vial cleanup path because both native catalogs still claim the empty vial remains. The HPLC settings category uses the existing display-only replacement mechanism, preserving cached registration, configuration keys and category-derived element IDs. Existing chemistry routes remain unchanged.

Both actual Harmony libraries pass 1,941 assertions each, including 1,920 calls through the unchanged `IaText.Get -> ModHelper.GetLocalized` lookup/formatting path across Korean/English/Korean, the actual relocated settings label/help callbacks, fallback and external-edit-preserving restoration. Only locale selection/identity and mod registration are fixtures; the HPLC heading is checked at the display projection boundary, not through a rendered UI. The exact 169-file 1.0.54 package passes the current game's official offline scanner with zero capabilities, hard flags, pending or deprecated findings under both Harmony libraries. The current read-only source guard verifies 42 installed identities and two optional absences; Workshop coverage reports zero missing keys. Generated bindings remain 1,850 routes, 1,072 static bindings and zero unsupported routes. No game launch, full Unity activation or visual/page-width proof is claimed.

The preceding 1.0.53 upload committed successfully and its public item identity was verified through the native Steam client. Its client-managed installation still differed at 167 paths after one successful native download callback. That result is not an exact-install proof; the exact local test package was retained and no automatic retry or web fallback was used.

After publication, the live Perks installation changed to 0.9.804 and the live-root source guard correctly rejected the old pin. A preserved-binary comparison covers 25 location deltas and 15 source-count deltas: the additions are diagnostics and internal identifiers, all EN/ZH/KO catalogs retain their reviewed byte hashes, and no translation route targets a changed type. No translation payload change is required by that delta. Keep the signed 1.0.54 package and its source snapshot immutable rather than silently rebinding the published package; the newer compatibility evidence is recorded separately. The release contract is validated against its preserved complete source snapshot, not misreported as a passing guard against the later live installation.

## 1.0.52 default-permission repair

The 1.0.52 release retains the user-tested default-permission DLL. It removes direct external member reflection, runtime-generated getters and compiled expression adapters from the added display overlays. It uses statically typed public APIs and the game's restricted `ModReflect` APIs instead. Upper Levels paper assets are read through folder-scoped `ModHelper` methods; no raw filesystem capability is requested. Native localization formatting is projected at game-owned call sites rather than by patching the restricted Unity localization formatter.

The manifest remains `<Capabilities />`. The DLL passed the current game's official offline scanner across 3,964 methods with no detected capabilities, hard flags, or pending/deprecated findings. The isolated scan supplies actual first-party Managed assembly identities because the standalone host does not initialize the live loader's game-assembly cache. No scanner rules or trust state are changed. The build reported no warnings or errors. The user subsequently confirmed that the installed test build works and authorized release 1.0.52; the verified DLL is unchanged. The assistant did not launch the game, and the user's report is not represented as an independently observed full runtime-flow proof.

## 1.0.53 mod updates and full-text review

This release integrates the reviewed mod updates on top of 1.0.52. The user confirmed that the preceding installed Smokers repair works; that report is user evidence, not an independently observed game run. The root DLL and manifest now contain the distributable 1.0.53 package. Installation, exact-package staging, SteamCMD upload and native Steam verification follow the required gates below; none authorizes launching or terminating the game.

The preceding full-corpus pass covered 40,246 unique rows and 48,783 payload occurrences. Sixty-six direct `opencodex/gpt-6-astra:high` packets reviewed 40,121 rows; the current-Perks review separately covered the remaining 125 parent rows and 723 native Korean records, totaling 852 reviewed occurrences. The original Korean patch remains the terminology and voice authority; no external translation or network content is used.

The primary packets approve 3,294 corrections. Seven paired-context follow-ups contribute 154 corrections, yielding 3,410 distinct corrected rows verified at all 4,073 JSON/CSV/XML locations with no placeholder drift in that pass. The VA-11 route alias follows the translated canonical CSV description; the old alias is removed. That historical pass retained 341 nonlinguistic rows and left 303 context-required decisions unapproved rather than guessing. The subsequent complete current Upper Levels review is recorded separately below. Current Perks additionally receives 124 CSV additions, ten CSV updates and three scoped dialogue-consumer fixes.

The read-only Workshop source guard binds 42 installed assembly identities and two optional absences. Upper Levels 0.9.34.2 is compared against the preserved prior binary rather than merely rebound to a new digest; the other existing source pins are not historical binary-delta claims. The checkpoint contains 42,501 target identities; runtime payloads and regenerated bindings remain authoritative.

Both actual libraries are tested separately in the game's embedded Mono: game Harmony 2.4.2 and the separate HPS compatibility distribution's HarmonyX 2.9. Legacy constructor resolution, Better Liquid Scanner formatting, the actual Joe-card string replacement consumers and the official offline scanner are exercised under both. The manifest remains `<Capabilities />`; the runtime adds no unrestricted external reflection or execution mechanism. Neither Harmony library, scanner policy nor trust state is replaced or patched to make the package load.

The scoped Perks proof passes 542 assertions, the six Disaster Day captain factories pass 7,452 assertions, the native clock-formatting proof passes 28,008 assertions, and catalog/settings-header checks pass 203 assertions. These are source/managed-consumer proofs with explicit locale or registration fixtures, not whole-game activation claims.

Smokers preserves raw dialogue and customer/phone names. Customer names are projected at six reads in five actual UI methods and at the two exact prediction-registry IDs, without poisoning the native name cache. The actual vendor `GetSellerSpot` branch remains reachable after localization. The exhaustive 178-key/328-occurrence/32-method shared-key scan also covers event titles, copied negotiation reasons, lighter item names and the lighter tag display; identifiers, dictionary keys and gameplay tags stay unchanged. The final identity and shared-display matrices have zero failed executable scenarios under both actual Harmony libraries, including cached-object locale changes, native event composition and restoration.

The standalone host cannot execute `Dialogue.SetText` through `RichTextBuilder.Add` past Unity's canvas service, or the full lighter factories past Unity sprite/shape services. Those two boundaries remain explicitly unverified; no fake GUI, substituted dialogue setter, live redraw, page-width, save-flow, all-target activation or in-game visual proof is claimed. Private source-bound review/proof evidence remains outside this repository. Offline verification does not launch the game or initialize Steam; the separately authorized native publication verifier runs only in a short-lived process with guaranteed shutdown. Smokers follows the text-only policy below; no translated image assets are shipped.

### Smokers text-only localization policy

At the user's request, Probably Smokers does not receive image translation. The five localized PNGs, image lookup/setter hooks, sprite caches, image restoration state, and build/release packaging entries are removed. Native card artwork, cigarette packaging, device artwork and vending-machine backgrounds remain unchanged. Item names, descriptions, dialogue, choices and UI text remain translated; existing book data retains its original image references.

The earlier `Lighter` report exposed an eager image dependency which rolled back text patches before `lucky_card_big` was loaded. Removing image localization removes that dependency entirely. `tests/SmokersStartup` exercises actual production `Apply` with empty sprite dictionaries, real `ModReflect` prerequisite checks and real Harmony installation. It now warms the actual `GameItem.GetDisplayName(bool)` consumer before applying the overlay, then checks Korean/English/Korean, both custom-name modes, player-assigned names, unrelated identifiers, raw stored names, original image resolver identity, and restoration. Registration and locale are explicit fixtures; a constructor-free native Sprite is only an opaque identity token, not a rendering substitute. No image decoding or in-game visual proof is claimed.

```powershell
dotnet build tests/SmokersStartup/SmokersStartup.csproj -c Release -p:GameManagedDir="$managed"
Copy-Item managed-ko-runtime.json src/ProbablyStolenKo.Localization/bin/Release/netstandard2.1/managed-ko-runtime.json -Force
python tests/HarmonyCompatibility/run.py "$game" `
  tests/SmokersStartup/bin/Release/netstandard2.1/SmokersStartup.dll `
  src/ProbablyStolenKo.Localization/bin/Release/netstandard2.1/ProbablyStolenKo.Localization.dll `
  "$harmonyDll" "$workshop/3847469289/ProbablySmokers.dll"
```

### Smokers tooltip title consumer repair

The follow-up screenshot showed a Korean type label and description with an English `Lighter` title. The actual `GameItemElement.GetTooltipBasic` title branches call `GameItem.GetDisplayName(false)`; testing the tiny `get_name` getter directly did not cover that consumer, whose getter reads may already have been inlined. The overlay now projects the three native-name reads inside `GetDisplayName` rather than detouring the tiny getter. The native custom-name branch, fallback identifiers, title formatting and stored item name are unchanged.

The permanent regression warms the native consumer before real overlay activation and checks its translated output afterward under both actual Harmony libraries. It also preserves a player-assigned name literally equal to `Lighter`, a different custom name, unrelated IDs and the original image references. The direct-getter test is replaced, not retained as a proxy for tooltip coverage. The full rendered tooltip still requires Unity and has not been claimed as visually verified.

### Smokers native lighter lookup coverage

The ordinary lighter's actual `Loc.T("打火机", "Lighter")` lookup is now present in the normal managed `result_by_argument` table as `打火机` → `라이터`, matching the existing Gippo and lighter-case entries. The approved wording is reused, not retranslated. The target contains 294 entries and the managed catalog contains 32,997; the strict compiled catalog count and canonical checkpoint are updated together. Raw gameplay tag literals remain `打火机`.

The native string-based `ItemDirectory.CreateEmptyItem` factory sets `GameItem.identifier`, not `identifierName`. The saved-item display scope now uses that actual stable ID; the regression no longer assigns a fabricated `identifierName` to represent a native-created lighter. This corrects the earlier fixture and covers previously stored English names as well as new translated names.

Before applying the display overlay, the regression loads the real runtime catalog, binds the actual generated postprocessors to both native `Loc.T` overloads and passes their result through native `SetName` and `GetDisplayName`. Both return `라이터` without any item-name display patch; unknown lookup keys retain their native behavior. The existing locale/custom-name/original-image checks still run under both actual Harmony libraries. Full Unity item sprite/shape factories and visual tooltip rendering are not claimed as executed.

### Upper Levels 0.9.34.2 cutover

The exact new DLL is `61f12224f5ba134ecadc6bde41b9524c71c48079b63485407ef0ed6e11e206d9`; its prior source is preserved separately. The native CSV format splits on the first comma, skips comments, dequotes values and expands escaped line breaks. Its EN/ZH dictionaries each contain 6,141 actual keys. Four comment pseudo-keys are excluded from live coverage. Four direct `opencodex/gpt-6-astra:high` reviews cover every native key; two independent Astra reviews cover all 922 proposed changes. The finalized payload adds 684 keys, corrects 236 existing values and removes 137 proven obsolete keys. No new context-required decision is silently approved.

The default-permission display overlay retains native Joe-card replacement needles and projects only the authored result, including the exact original Korean card name. Runtime data now contains nine current Upper routes with 16 literal entries plus two manifest entries. The complete supported-mod snapshot generates 1,850 routes, 1,072 static bindings, no unsupported bindings and seven refresh bindings.

Under each actual Harmony library, the unmodified `Upper.L -> ModHelper.GetLocalized` consumer passes 25,529 assertions across 25,521 native lookups, including 954 formatted templates, Korean/English/Korean, English/key fallback, restoration and external custom text. Only a constructor-free locale object's selection, identity and identifier are fixtures; the lookup, formatting and fallback method bodies are not replaced.

Seven current book files are independently hash-bound. The new auction guide title reuses the approved item-name translation, and the expanded perfume guide covers pages eight and nine. Actual restricted `CaptureFile` reads and `Visual.Value` projection pass 236 assertions per Harmony library for 50 title/page labels, changed-source rejection, custom names and unchanged serialized authoring data. Original book artwork and IDs are untouched. These managed-consumer proofs do not claim TMP rendering, focus, save/reload or whole-game activation.





## 2026-12-02 current-DLL review

The current pass reviews eleven installed managed targets against bound local inventories. Read-time aliases cover CS weapon, visitor, case and derived-model names without rewriting catalog identities. The managed display overlays preserve raw diagnostics, stored names, player-entered text and selection keys. The current chemistry guide has 36 link targets and seven new cultured-meat note keys.

Perks' latest source reverses the Vanessa option getter to its actual suppression flag. The Korean caption and help now describe blocking visits, and the correctly quoted overlay supplies the otherwise malformed native Korean Millions description. The parody title and its option reference remain `데이 아 밀리언즈`.

Verification uses the game's Mono: seven reachable managed-consumer scenarios passed, and the CS/Agri lookup proof passed 61,982 assertions. These are not live Unity GUI, animator, input-focus or save/player proofs. All-target Harmony installation cannot be certified in the standalone Mono host because native Unity class initializers require the engine; failed or timed-out attempts must not be reported as passing. Runtime JSON/CSV payloads and the refreshed checkpoint remain the authoritative continuation inputs.


## 2026-11-18 direct-model review inventory

The ten-target update wave is recorded under `localization_review` in `parr0t-continuation-state.json`. Its per-target `reviewed-direct.json` SHA-256 values, integrated counts, direct assigned-model provenance, and categorical source-absent exclusions are the deterministic resume boundary. Only those reviewed-direct artifacts were accepted; the deleted contaminated Agri artifact is not a source and must not be recreated.

Resume from the tracked runtime JSON, CSV overlays, generated bindings, Space Coffee artwork, and release-checkpoint identities. Do not reintroduce Agri's 647 source-absent route entries or dead dynamic helper, and do not route Gun Mod Tarkov's one source-absent row. Probably Helpful owns no concrete runtime wording: its reviewed package/preview identities remain inventory evidence rather than invented runtime localization keys, while the external Containers+ lookup text stays with the existing Containers+ overlay.

The managed source guard binds the current assemblies for all ten targets, including identity-only managed records for CSV-backed or helper-only mods. A changed assembly digest invalidates the corresponding reviewed inventory before any candidate reuse.

The post-wave deterministic repair is recorded under `localization_review.fresh_repairs`. The refreshed Perks: Probably Fun assembly retained the already reviewed localization identity set (`added=0`, `changed=0`, `removed=0`) and all 613 visible identities remain covered by its native Korean catalog. Upper Levels added `act1.dex.bye`; its directly reviewed Korean overlay entry and review fingerprint are pinned in the release checkpoint.

The 2026-11-20 AI Emporium update adds five Korean CSV entries for upgrade cost sharing. The English source, Korean wording, and format tokens were checked directly; this CSV update does not re-attest the changed managed assembly.

The managed follow-up adds 16 AquaSense settings and tooltip entries, 228 Agri Expansion entries across exact one- and two-argument lookups, and 17 Deep Space Mine entries for furnace and diagnostic panels. Gun Mod Tarkov's current callback signatures restore existing Korean settings and button text. Only AquaSense, Korean Translation, and Visible Item Durability have exact pre-update binary comparisons for this wave; the other changed source identities remain unbound pending complete source evidence.

The current-DLL pass adds 25 Deep Space Mine locale keys, 86 CS Weapon Expansion UI and dialogue entries, and 13 Gun Mod Tarkov stat labels. The Agri Expansion review uses the original Korean Translation's Eleanor dialogue as its voice authority: she addresses the shopkeeper in 해요체, with the established spellings 엘리너, 파스텔 사, 뉴트리프루트, and 데이터 드라이브. Contract, investigation, and ending dialogue retain their branch conditions and sequence; active, fallback, and saved-text routes share the revised wording.

The next pass re-inventories the installed Agri Expansion, AI Emporium, Local Station Events, CS Weapon Expansion, Perks: Probably Fun, Upper Levels, Charles Chemistry, Space Coffee, and Gun Mod Tarkov DLLs. It traces constructed keys and indirect book, settings, equipment, event, and dialogue display paths to the native locale tables or tracked overlays. The old matching DLL binaries were not available for a binary-to-binary comparison. The updated SHA-256 values identify the newly reviewed installed sources, not a comparison against those unavailable binaries.

Agri Expansion adds Korean for composed crop and livestock labels, water-source summaries, tailoring steps and headings, the final farm terminal repair list, and uniform effect summaries assembled from numbers and text. Perks: Probably Fun adds Korean for the companion's ending choice and the preset numbering tooltip. Key IDs, saved values, placeholders, and numeric calculations are unchanged. See [KOREAN-LOCALIZATION.md](KOREAN-LOCALIZATION.md) for the original patch glossary and Eleanor's dialogue register.

The signed farm record uses the completed-delivery wording after claiming the reward, not the earlier contract's future tense. The evidence handoff keeps Eleanor's polite register, while the private research note retains memo style and uses the original patch's 뉴트리프루트 spelling.

The 2.0.11 farm update revises the cooking preview and the tailoring manual's nine profession pages. Ingredient size changes the double-yield chance, while the chef uniform can grant one additional serving. The tailoring material label `Pure water` is `순수한 물`; the separate game water-grade display keeps the original Korean patch's `정제수`. Perks 0.9.678 moves the landlord dispute choice and adds a not-enough-cash message already covered by the mod's native Korean CSV.

The bridge also covers DuoJi's hotkey panel, key settings and user-facing feedback using exact IL routes, without changing configuration keys or save values. The installed manifest audit preserves English titles, translates Chinese-only titles into English, and localizes descriptions from the current source manifests.

Claims & Uprisings uses its own indexed XML language loader. Probably Translated ships the index and translations in its root `Languages` tree; there is no second mod or install step. The game manifest prerequisite declares the relationship used by the game and the Claims language loader. The game warns but does not disable Probably Translated if Claims is absent; the bridge only applies the Claims integration to the enabled source mod.

The integrated tree covers all 1,910 keys in Claims & Uprisings 1.1.4's 66 English XML files, including the four empty-jug withdrawal strings. Japanese and Traditional Chinese have the same key set. If Claims excludes Probably Translated from its content framework because another source mod is absent, the bridge adds this translation pack to its language sources only when Claims' own dependency check permits it. The original installations are untouched.

The next installed-source review updates four fingerprints. AI Emporium 1.3.69 splits the aquaculture log into water/fish counts and an optional roe count. CS Weapon Expansion 0.5.48 adds four Cyberpunk weapon names and their opening-view descriptions; its native Korean registration already covers tooltips and the renamed CF agents. In Perks: Probably Fun 0.9.680, the newly added non-key strings belong to diagnostic logging; the changed dialogue and preset UI still resolve through existing native Korean keys and perk localization. The bound prior IL inventories and the installed Claims baseline supply the comparison; the upstream DLLs are not distributed here.

Vanilla Chemistry Expansion 1.9.0 and Holographic Trading Panel 1.3.2 use the Workshop CSV overlay, with 486 and 75 keys respectively. Their current DLL fingerprints also cover non-CSV display paths: the chemistry settings groups and cartel phone label, and the trading panel's item appraisal, customer indicators, and formatted screen text. The original Korean Translation's terms and UI labels apply to shared concepts; `드림 톡신` is a mod-only liquid. The upstream installations are not modified.

Upper Levels: Probably DLC 0.9.29.1 adds 185 CSV keys, including crate keycards, trading calls, and Act 1 scenes. The installed source also changes prior instructions for crate opening, printed-organ value, and repeat-customer reputation. Unbox Moment 1.5.2 changes font selection; Perks: Probably Fun 0.9.681 changes buyer filtering and logs. Their existing visible text coverage is unchanged. The three current DLL fingerprints are recorded alongside the runtime catalogs.

The next installed-source pass covers Smart Inventory Arrange 3.17.64-mono.2, AI Emporium 1.3.72, Station Events 1.4.0, CS Weapon Expansion 0.5.50, Perks: Probably Fun 0.9.690, Upper Levels 0.9.29.2, and Claims & Uprisings 1.1.5. The Smart Inventory update applies the compact-layout notice only to Korean and drops the obsolete timing setting bindings. Station Events keeps its native event text and refines the new shared-pool settings in Korean. Claims adds three indexed tutorial strings (1,913 total); its settings heading also resolves the raw key captured before the language index loads.

The Workshop CSV overlays add 13 AI Emporium keys and two Upper Levels keys, correct five AI Emporium help strings, and update three Perks descriptions. CS Weapon Expansion's current cassette and market terminal text are natively localized. The item-description review uses the rendered line width, not CSV character count; the market terminal tooltip wraps before rendering. The half-screen rule is recorded in [KOREAN-LOCALIZATION.md](KOREAN-LOCALIZATION.md#번역검수-지침).

Better Liquid Scanner passes the lookup key and original format arguments to its localization method. The bridge substitutes the reviewed template before formatting, preserves the native invariant culture, and leaves unknown keys to the original method.

Smart Inventory Arrange 3.17.66 retains the current settings and compact-layout notice. Its previous wildcard route also matched punctuation unchanged by the translation, which attempted to patch `StartupPrewarm.Run` and produced a Harmony exception-block error. Removing the identity replacements keeps those methods out of the generated patch set without changing any displayed text.

The next installed-source review updates 11 DLL identities. The Korean CSV overlays add 188 previously uncovered keys and four Perks overrides for native Korean, and revise existing text against current sources. The settings display overlay covers the new Vanilla Chemistry wine group, Probably Flyers settings groups, and the Perks endless-mode notification without adding manifest prerequisites. The Brewing Expansion and Gun Mod Tarkov descriptions reflect their current source manifests. Where the exact earlier DLL is unavailable, the evidence is the pinned locale checkpoint and the currently installed display paths, not a binary-to-binary claim.

Claims & Uprisings 1.1.14 adds 34 indexed strings for battle loot, food-point conversion, the purifier core, contact services, and the console. The resource notes reflect the new calorie accounting. The current DLL preserves the bridge's localization method and fields, but its early settings group now falls back to `Interior Expansion` instead of the raw localization key. Both values are covered for Korean display. The index covers 1,947 keys in 66 files.

Release 1.0.44 reviews the installed Smart Inventory Arrange 3.17.70, AI Emporium 1.3.77, CS Weapon Expansion 0.5.51, Perks: Probably Fun 0.9.719, VA-11 Hall-A 2.1.9, and Claims & Uprisings 1.2.13. AI Emporium adds 17 keys; Claims adds 169, revises 10, and removes one across the 2,115-key index. The CS card descriptions match the untouched lookup argument, so they cover both new and saved cards without changing item data. VA-11 quote wrapping happens on lookup; it leaves recipe artwork and already saved drink descriptions unchanged. The two consecutive Pipette merchant lines use the same register.

Perks uses the game's locale and active starting-perk APIs, so the Korean faction and inspection wording needs no manifest prerequisite. The native inspection-key scope is mirrored rather than applied to unrelated uses of `검문`. Vanilla Chemistry Expansion 1.10.1 changed its DLL without changing its text tables.

The 1.0.44 release rebaselines AI Emporium and Probably Helpful against their current installed assemblies, not a binary-to-binary comparison with unavailable historical DLLs. DeepSeek's bottling and hydroponics audit now passes through every value supplied by the current AI Emporium DLL. Probably Helpful forwards caller text and external item keys; the installed Probably Containers consumer's 14 keys are covered by its own overlay. Neither assembly requires an additional managed route.

Perks 0.9.719 moves the first Trade Commission visit under Unlicensed Operation to day 3. The current IL retains the seven-day interval while the shop has no permit; the Korean description preserves that condition and interval.

XIAOWO-KitchenBusiness 2.1.6 keeps its translations in an embedded English-keyed dictionary, not a Workshop CSV. The Korean overlay matches the original lookup before formatting, and also covers the assembled Brewing cookbook notice, missing-reference ingredient names, machine summary fragments, and the title printed on the open service card. It preserves the original card artwork and number. The game grants ModReflect target access through the declared Kitchen prerequisite; the bridge has no CLR reference to the Kitchen DLL.

The Kitchen review uses the Chinese dialogue operands and the actual visitor branches: the opening supplier visit and the day-10 introduction both connect to the recurring supplier dialogue. The Korean catalog review covers 817 embedded keys and 12 indirect entries. It preserves source keys and format arguments, including the composed phone booking and delivery statuses. Kitchen inventory is registered in the item directory and sold via Kitchen visitors and the tablet; the `RemoveCommissaryStock` hook only adds ingredients to the food thief's counter stock. Kitchen does not register any Wild’s Network upgrades.

The next installed-source pass covers ten updated mods. Upper Levels 0.9.31.4 adds 1,069 CSV keys, revises 26, and removes 19; the new Navy branches, quantities, and Act 1 dialogue follow the installed English and Chinese catalogs. GoFishing 2.6.0 adds 469 entries (one intentional blank) and revises the breeding-grade rules. Pen’s Pipette 1.2.0 adds 11 container-binding entries without changing the seller’s voice.

AI Emporium 1.3.78 adds 15 delivery and feeding entries and revises its delivery instructions. Perks: Probably Fun 0.9.722 excludes startup-only perks from the Hawaii Training and Star-Crossed draws; the two Korean descriptions reflect that rule. Claims & Uprisings 1.2.15 adds 15 indexed keys, revises two, and adds four managed console messages, including the updated tactical test fighter signature. The Korean index still resolves 73 files.

CS Weapon Expansion 0.5.53 supplies native Korean for its new visitor speech and Cyberpunk descriptions. The overlay adds the missing market filter defaults and case-preview diagnostics, and wraps the overlong description. Space Coffee 4.3 retains its dynamic recipe and grade keys; existing machine text is corrected. Dr Jojo’s Containers 1.0d retains its 14 locale keys and uses the current manifest. The Better Liquid Scanner 1.2.3 binary diff changes layout without changing player-facing text or the format lookup. The recorded hashes identify the current inspected binaries; historical binaries or full source tables were not available for every target.

The 1.0.47 release candidate passes the Workshop coverage and managed source guards (36 installed records, two optional absences). Generated bindings resolve 1,281 routes into 499 bindings with no unsupported routes. The isolated Harmony smoke exercises the current CS Weapon Expansion case-preview error and market filters, the Claims & Uprisings `SoldierIdentity` overload, and both updated runtime catalogs.

Smart Inventory Arrange 3.17.72 moves 24 F6 settings callbacks from `<Initialize>b__76_*` to `<Initialize>b__84_*`; their original English and Chinese operands are unchanged. The current catalog and regenerated bindings also cover the tab-name option, release notice, and named routing feedback. The tab-matching vocabulary is not modified. The offline queue applied all 113 consolidated bindings with no skips and exercised the new routing output against the installed DLL.

The Agri Expansion 2.0.11 book review adds the three missing crop bodies and translates farm chapters before the game paginates them, using the same glossary in the quick guides. Cookbook reviews match both native language results, including their exact dash punctuation. The perfume recipe builder translates its names and effect summaries after reading the selected array element, before adding prices and aroma levels; it leaves the source arrays and other locales intact. The offline game-Mono probe passed all four paths against the installed Agri DLL (89 exact bindings applied, none skipped). It does not cover Unity page layout or registry refresh.

The 1.0.49 Workshop follow-up covers AI Emporium 1.3.79's two new Claude appraisal messages and its revised inspection instructions, plus Vanilla Chemistry Expansion 1.11.0's condenser and still descriptions, controls, and status text. The current DLLs use the existing localization lookups, including the dynamically constructed cooling-mode keys. The offline game-Mono probe loaded both runtime catalogs and verified the new equipment descriptions, coolant format arguments, and updated dialogue without opening the game.

The 1.0.50 CSV update covers GoFishing 2.6.1's tournament and nautilite views, AI Emporium 1.3.81's surplus-harvest options and revised Claude lines, Upper Levels 0.9.31.6's crate, navy, and profession traits, and Vanilla Chemistry Expansion 1.11.1's Cartel merchant setting and updated equipment text. It checks the published source keys and their localized display paths; it does not re-attest a full managed assembly inventory for those versions.

The next installed-source review covers Smart Inventory Arrange 3.17.77, Probably a Farm Story 2.0.14, Probably Mined 0.4.0, Gun Mod Tarkov 1.7.1, Perks: Probably Fun 0.9.794, Pen's Pipette 1.1.5, Vanilla Chemistry Expansion 1.11.1, and Claims & Uprisings 1.6.6. Mined uses both managed text routes and a native CSV for book pages and the wanted notice. Pipette 1.1.5 was the installed build and no longer exposes the container-binding keys. Perks keeps preset values unchanged while localizing their displayed labels.

Claims adds 748 indexed translations, revises 22 and removes one retired key; its 2,877 Korean XML keys match the current indexed English set. Keep its previous full-source fingerprint until the remaining diagnostic paths and shared rows lacking prior English evidence can be reviewed. The existing GoFishing and Upper Levels CSVs cover the same source builds reviewed for 1.0.50; the exact assemblies for their older managed pins and the Korean Translation pin were not available for comparison.

## 2026-12-02 translation maintenance inventory

This inventory records the translation maintenance prepared against 1.0.51; its translation payloads are retained in 1.0.52. The Workshop CSV pass adds 1,760 keys, revises existing translations, replaces the 14 obsolete Containers+ prefixed keys, and removes three overrides now owned by native Korean. It covers the new Gunsmith range and auction text, Upper Levels perfume and Act 2 branches, GoFishing duel medicine and return notes, Vanilla Chemistry cultured meat, and adjacent Disaster Day dialogue in Eleanor’s established polite register. Kristin’s newly added supplier and collector dialogue uses one consistent polite register, including the shared customer responses.

Claims & Uprisings 1.8.12 adds 116 indexed keys, updates one changed-source row and 43 current-source corrections, and retires the night-only action restriction. The Korean language index resolves all 2,992 current keys through the source mod’s actual XML loader, including the factory delivery terminal. The manufacturing manual follows the implemented repeated nightly work budget and conditional stock supply where the English catalog is stale.

The managed update binds the new farm trade/wine text before composition, keeps the two prerequisite-label contexts distinct, and translates handbook bodies before pagination without replacing the shared source arrays. It updates female shorthorn milk ages/yields and storage capacity, migrates Smart Inventory and farm callback names, repairs the Korean Joe/Kai business-card rename, and localizes the Helpful modules panel and new console feedback. The two new target-scoped reflection routes declare Upper Levels and Probably Helpful as prerequisites.

Seven changed managed source identities were refreshed after their source/call inventories and routes were reviewed. Full managed-source attestation remains pending for GoFishing, Gunsmith, Upper Levels, and Claims: their previous complete bound baselines were unavailable or previously incomplete. Their older full-source pins are deliberately retained; current catalog/route review is not represented as a complete binary-to-binary delta. Do not use `--record` to clear this limitation.

Offline game-Mono proof loaded both runtime catalogs, resolved 597 generated targets, applied 88 changed bindings, exercised farm translation before composition/pagination with English preserved, and loaded all 2,992 Korean XML entries through Claims’ native loader. Changed translation rows passed placeholder/image/gap-token integrity checks. The headless probe emitted an unavailable Unity `GameObject.activeSelf` internal-call warning; it is not an in-game visual, layout, or initialization proof. No game installation, game launch, commit, push, or publication was performed.

## Cro pack coexistence

The [Cro pack's maintained support list](https://gall.dcinside.com/mgallery/board/view/?id=probablystolen&no=1248), checked at its 2026-12-03 10:50 update, supersedes its Steam description for coverage. Match source mods by Workshop item ID, not the display name. Enable both packs and all ten overlaps when running a coexistence check; GoFishing and Fishing Cuisine Expansion list each other as prerequisites. Include Perks: Probably Fun as a non-overlapping control.

| Expected owner when both packs are enabled | Manifest ID | Workshop item |
| --- | --- | --- |
| Cro | `ps-fishing-gameplay` | `3829110153` |
| Cro | `brewing_expansion` | `3829730904` |
| Cro | `tobacco_expansion` | `3832840208` |
| Cro | `ai.emporium` | `3832941698` |
| Cro | `gunsmith_expansion` | `3834619049` |
| Cro | `fishing-cuisine-expansion` | `3830031787` |
| Cro | `upper_levels` | `3838944803` |
| Cro | `Pen_mod_pipette` | `3829409725` |
| Cro | `vanilla_chem_ext` | `3832077837` |
| Cro | `sfi.storageappearance` | `3837983447` |

Run with Korean selected and restart after each enable-state change. All ten overlapping mods must be skipped only while Cro is enabled; Perks: Probably Fun must retain its overlay in every state. Check both registration orders and an enabled local copy with Cro's shadowed Workshop ID. The bridge checks the live loaded mod list once per successful activation. The public listing establishes mod-level ownership, not key-by-key coverage of Cro's package.

## Required inputs

Keep the current game installation and installed mods read-only. Do not copy game assemblies, decompiled output, logs, credentials, or private workspace data into this repository.

Continuation requires:

- Parr0t branch `sdk-unity-2021.3` pinned to commit `5cc62680c02156b8487de6b306714b0064a260b4`.
- A local `GameManagedDir` containing `Assembly-CSharp.dll`, `0Harmony.dll`, `Newtonsoft.Json.dll`, and the referenced Unity assemblies.
- A read-only Workshop root containing the currently installed supported mods for translation inventory.
- PowerShell, Python 3.11 or newer, Git, and a .NET SDK capable of building `netstandard2.1`.
- Mono.Cecil 0.11.6 only when managed bindings must be regenerated. `tools/Validate-Continuation.ps1 -VerifyGeneratedBindings` downloads the pinned NuGet package when `-Cecil` is omitted and rejects an unexpected package digest.

## Verify a fresh checkout

Before inspecting or changing installed mod content, initialize the external Parr0t workspace and enter its text-free control plane. Then run this from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Validate-Continuation.ps1 `
  -GameManagedDir "path/to/Probably Stolen_Data/Managed" `
  -Parr0tRoot "path/to/parr0t" `
  -DotNet "path/to/dotnet" `
  -Python "path/to/python-3.11-or-newer"
```

The verifier performs all repository contracts in one pass:

- canonical Parr0t checkpoint validation and pinned SDK verification;
- artifact and translation-tree digest verification;
- manifest, payload count, CSV shape, and generated constant checks;
- a clean release build against the supplied read-only game assemblies.

A clean checkout is resumable only when it prints both `continuation=ok` and `continuation-build=ok`.

Managed binding regeneration additionally requires a read-only snapshot containing every managed mod named by `managed-ko-runtime.json`; absent optional mods cannot be reconstructed from copyrighted assemblies that are intentionally not committed. With that complete snapshot, add:

```powershell
  -VerifyGeneratedBindings `
  -WorkshopRoot "path/to/complete-supported-mod-snapshot"
```

This additionally regenerates bindings to a temporary file, requires `unsupported=0`, and byte-compares the result with the tracked generated source. Normal translation-only continuation does not require absent optional mods: the reviewed generated source remains tracked and the runtime skips missing prerequisites.

## Build

```powershell
dotnet build src/ProbablyStolenKo.Localization/ProbablyStolenKo.Localization.csproj `
  --configuration Release `
  -p:GameManagedDir="path/to/Probably Stolen_Data/Managed"
Copy-Item src/ProbablyStolenKo.Localization/bin/Release/netstandard2.1/ProbablyStolenKo.Localization.dll `
  ProbablyStolenKo.Localization.dll -Force
```

The tracked root DLL is the immutable released artifact and its digest is enforced by the continuation contract. A fresh build may differ byte-for-byte when the .NET compiler or referenced game assemblies differ, so validation proves that the tracked source still compiles rather than replacing the released DLL. The DLL contains no assembly reference to optional target mods. Generated patch classes remain disabled during the loader's assembly-wide Harmony scan; the bridge applies only reviewed target bindings for enabled prerequisite mods. Runtime preparation consolidates compatible bindings that target the same method so Harmony never rebuilds one method twice for equivalent translation routes. The display overlay also indexes exact values from result and argument routes, not only literal routes, because mod initialization may cache source-language names before the managed Harmony binding is installed. A target's optional `display_replacements` map supplies reviewed exact display values and replaces those terms only inside already-Korean mixed strings; it must never contain identifiers or broad prose fragments. Use `force_exact_patch` for direct literal builders such as custom document pages that combine text before assigning it to a display control.

### Harmony compatibility check

Constructor routes resolve their targets in `HarmonyTargetMethod`, after the `HarmonyPrepare` gate. Do not put the declaring type and constructor kind in a named-type `HarmonyPatch` attribute: the loader reads attributes before `Prepare`, and the game's Harmony 2.4.2 and the BepInEx HarmonyX 2.9 in Hangul Patch Studio's 20261115 package expose different overloads.

Build the test with the same `GameManagedDir` as the mod, then run it once per `0Harmony.dll` using Windows x64 Python. For HarmonyX, point to the extracted `BepInEx/core/0Harmony.dll` with its sibling dependencies intact; do not install the external patch to run this check.

```powershell
dotnet build tests/HarmonyCompatibility/HarmonyCompatibility.csproj -c Release -p:GameManagedDir="$managed"
python tests/HarmonyCompatibility/run.py "$game" `
  tests/HarmonyCompatibility/bin/Release/netstandard2.1/HarmonyCompatibility.dll `
  src/ProbablyStolenKo.Localization/bin/Release/netstandard2.1/ProbablyStolenKo.Localization.dll `
  "$harmonyDll"
```

The harness uses the game's Mono to run the mod scanner and Harmony's assembly scan, then checks exact instance and static constructor resolution. It does not start the game or modify the installation.

To exercise scanner formatting, use the packaged bridge DLL with `managed-ko-runtime.json` next to it and append the installed `BetterLiquidScanner.dll` path to the same command. This checks the native scanner method with the generated Harmony patch and verifies substituted amounts, the multiline tooltip, and the original behavior for an unmapped key.

### Startup patch timing

`Player.log` records one `Managed patch timing:` line per completed managed target, including targets with no bindings. `queueMs` is enqueue to first work; `betweenSlicesMs` is time between patch slices after the target starts. These are wall-clock waits and can include other game work. `bindingMs` includes binding setup and cleanup. `resolveMs` includes the one-time type index (`typeIndexMs`) and per-method `ModReflect.Target(Type, ...)` calls. `indexedTypes` counts the distinct, unambiguous types needed by the queued bindings. Harmony uses the same overloads and order as before. `harmonyMs` measures direct application including patch method setup; constructor resolution and application remain in the Harmony class processor (`constructorHarmonyMs`). `finalizeMs` covers refresh and display overlay work. The `slowestBinding` ID links the slowest binding to `GeneratedManagedBindings.cs`; when the first binding is slowest, its time includes index construction.

The type index is scoped to one queued target and uses the public `ModReflect.Types(modId)` API. Missing or ambiguous type names are skipped with a binding error, never searched in another mod. Overload selection and declaring-type access checks remain in `ModReflect.Target`.

A missing binding stays local to that binding. A target that fails to finalize is not marked applied; a separate rollback failure is logged, and the startup queue still advances. If Harmony cannot unpatch the failed target, its owner is retained for shutdown cleanup.

Do not add `resolveMs`, `harmonyMs`, or `constructorHarmonyMs` to `bindingMs`; they are already included. Compare `bindingMs` and `betweenSlicesMs` before treating the old enqueue-to-completion line as patch execution time.

### Labeler display recovery

The labeler and its item tooltip re-read only cached `Mechanic` translation errors for vanilla category and condition keys. The overlay changes display output, not the shared category or condition caches, label choices, item identifiers, or value modifiers. Lookups happen on demand without depending on Vanilla Chemistry Expansion or Claims & Uprisings.

### Liquid component name recovery

The vanilla chemical and water scanners and AquaSense's composition tooltip re-read the current `Mechanic` entry when the cached component name is `Translation Error 'liquid_…' in Mechanic`. Valid names and unresolved errors pass through unchanged. The fix does not add rows, change quantities, or write to the shared liquid cache. The vanilla patches do not depend on Claims & Uprisings or AquaSense. The AquaSense patch still runs with Cro enabled and uses any translation the active pack supplies through the game's lookup.

### Module effect tooltip recovery

The first item tooltip with a module effect installs a Harmony patch on the game's shared effect tooltip. Deferring the patch avoids running the effect cache initializer during mod startup. Only cached `mech_module_effect_…` errors from `Mechanic` are looked up again; successful results use the current game table and the stock 0.46D format arguments. Normal text and unresolved errors pass through, and the shared cache and effect mechanics remain unchanged. Recheck the description arguments against the stock initializer when updating the target game version.

### Workshop text and hologram layout

Workshop CSV translations decode `\n` in values like the game's native localization loader. Quoted multiline fields remain supported.

In Holographic Trading Panel, Tobacco Expansion's preference section contributes its visible height to the info column before the wholesale summary is positioned. The compatibility patch does not change prices, preferences, or the native tablet layout.

## Required local test gate

Every release must install the exact distributable package from the repository root into `Mods/ProbablyTranslated-Test` before Workshop staging. Close the game before `Install` or `Remove`. The gate never modifies game assemblies or Workshop content directly.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Release-TestGate.ps1 `
  -Action Install `
  -GameRoot "path/to/Steam/steamapps/common/Probably Stolen"
```

The gate never launches the game. Keep the exact local test package installed while staging, uploading, and verifying the client-managed Workshop copy. Remove it only when verification succeeds:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Release-TestGate.ps1 `
  -Action Stage `
  -GameRoot "path/to/Steam/steamapps/common/Probably Stolen" `
  -WorkshopRoot "path/to/Steam/steamapps/workshop/content/4348910" `
  -StageDir "path/to/Workshop/staging/content"
# Upload through SteamCMD, then verify through the Steam client API as described below.
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Release-TestGate.ps1 `
  -Action Remove `
  -GameRoot "path/to/Steam/steamapps/common/Probably Stolen"
```

`Stage` requires the exact local Mods test copy to remain installed and rejects packages changed after installation. Rebuild or translation changes invalidate the receipt and require a new install cycle.

## Required Workshop publication path

`workshop/description.bbcode.txt` is the canonical Workshop description. `workshop/localized-metadata.json` binds the public item, title, description file, and every managed Steam locale.

Workshop content and default-locale metadata MUST use SteamCMD `workshop_build_item` with the reviewed VDF and the exact directory produced by `Release-TestGate.ps1 -Action Stage`. A successful content release requires `Committing update...Success`.

```powershell
steamcmd.exe +login <account> `
  +workshop_build_item path/to/probably-translated.vdf `
  +quit
```

Localized title and description synchronization MAY use Parr0t's standard-library-only `scripts/sync_steam_workshop_metadata.py` with Valve's native Steam API. The manifest binds the expected owner; apply requires an online authenticated Steam client on that exact account, the exact published-file ID, and the reviewed Steam API SHA-256. The selected DLL MUST be a first-party Valve-signed binary or an exact locked dependency already approved by Parr0t's dependency contract; never acquire or execute a third-party Workshop publisher. A Steam API error holds the localized update instead of falling back to an unapproved tool.

```powershell
python path/to/parr0t/scripts/sync_steam_workshop_metadata.py `
  --manifest workshop/localized-metadata.json `
  --steam-api path/to/steam_api64.dll `
  --apply `
  --approve-item 3838981739 `
  --approve-steam-api-sha256 <reviewed-lowercase-sha256>
```

For a branch-versioned Workshop item, ensure that the latest content is actually registered for the supported game branch. The owner can edit the latest entry's supported game versions on the official Change Notes page. Merely adding `game_branch_min`/`game_branch_max` to a SteamCMD VDF was insufficient in the observed 1.0.55 upload; do not present that as a verified publishing contract. Require native supported-version readback and an exact installed-file comparison. Never switch the user's game branch or rewrite Workshop cache files to manufacture a match. See Valve's [Steam Workshop Item Versioning](https://partner.steamgames.com/doc/features/workshop/itemversioning).

### Workshop verification

Verify only through Valve's native Steam client API (`ISteamUGC`), after SteamCMD exits. Use the reviewed Valve library and the authenticated client on the expected account. If SteamCMD disconnected the desktop client, leave verification pending until the user reconnects. Never use SteamCMD, the Steam Web API, `steamcommunity.com`, browser automation, or HTTP requests as a verification fallback.

- Bind the exact item ID, owner, app, visibility, ban state, and required tags. For content, verify that the client-managed install is current and compare its package files against the staged package. Do not treat an upload acknowledgement or a stale install as proof.
- For a localized release, verify English (`english`) and Korean (`koreana`) once each. If both match and all requested submissions succeeded, locale verification is complete; do not read back the other languages. Skip locale readback for content-only uploads. For fields unavailable through the client API, report the verification limit.
- Keep at most one network-bearing UGC request in flight, then wait at least one second after completion before sending another. Stop immediately on rate limiting, access denial, offline status, or timeout. Do not retry automatically or switch clients, accounts, IPs, or endpoints. Respect any reported cooldown and resume only outstanding checks on later user authorization.

### Workshop 패치노트 규칙

SteamCMD VDF의 `changenote`는 첫 줄에 `Probably Translated <VERSION>`을 쓰고, `<VERSION>`에는 배포 패키지의 `manifest.xml`에 있는 `ModVersion` 값을 넣는다. 이후 실제로 배포된 수정사항을 한국어로 작성하고, 각 항목을 별도 줄에 `- `로 시작한다. 아래 두 항목은 형식 예시이며, 최소·최대 개수 제한은 없다.

```text
Probably Translated <VERSION>
- 수정사항 1
- 수정사항 2
```

세션이나 작업자의 의견·추측, 누락·미번역 데이터와 그 수치, 아직 반영되지 않은 작업은 패치노트에 넣지 않는다. 필요한 누락 정보는 내부 검증 기록에만 남긴다.

## Regenerate managed route bindings

Run this whenever a supported managed mod or `managed-ko-runtime.json` changes:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Expand-ManagedRoutes.ps1 `
  -ManagedRuntime managed-ko-runtime.json `
  -WorkshopRoot "path/to/Steam/steamapps/workshop/content/4348910" `
  -GameManagedDir "path/to/Probably Stolen_Data/Managed" `
  -Cecil "path/to/Mono.Cecil.dll" `
  -Output src/ProbablyStolenKo.Localization/GeneratedManagedBindings.cs
```

The command requires a read-only snapshot containing every managed target in the runtime and must finish with `unsupported=0`. A changed route or binding count requires matching runtime constants and continuation-state regeneration; an unsupported binding holds the update.


## Installed managed-source identity gate

An old translation inventory is never evidence for a newly installed managed assembly. Before declaring that a managed mod has no added or changed text, verify the exact installed binary:

```powershell
python tools/managed_source_guard.py `
  --managed-runtime managed-ko-runtime.json `
  --workshop-root "path/to/Steam/steamapps/workshop/content/4348910"
```

The guard verifies the SHA-256 and relative path recorded under each installed target's `source_identity`. Missing optional mods remain valid. An installed target with no binding, a missing bound assembly, or a digest mismatch fails closed and invalidates the previous completeness claim.

On a mismatch, do not begin with another broad full-content scan. First compute the old/new source-identity delta, preserve reviewed candidates only where source and location identities are unchanged, then translate and review added or changed entries and remove stale routes. Regenerate and verify exact IL bindings before accepting the update.

Only after the current source inventory, translations, and routes pass review may the reviewed assembly identities be recorded:

```powershell
python tools/managed_source_guard.py `
  --managed-runtime managed-ko-runtime.json `
  --workshop-root "path/to/Steam/steamapps/workshop/content/4348910" `
  --record
```

`--record` acknowledges a reviewed source version; it is not a repair for stale translation data. Pass `-WorkshopRoot` to `Validate-Continuation.ps1` during every installed-mod update so this guard runs before build validation.

## Resume an update

Run the exact installed-key coverage audit before and after changing Workshop overlays:

```powershell
python tools/audit_workshop_coverage.py `
  --workshop-root "path/to/Steam/steamapps/workshop/content/4348910"
```

The final scan must report `workshop-coverage=ok`. It distinguishes native Korean coverage, private overlay coverage, stale keys, malformed source records, and mods that are not installed; never infer missing translations from locale averages.

1. Validate the fresh checkout before reading installed mod content.
2. Treat all installed game and Workshop files as read-only.
3. Run the installed managed-source identity gate before reusing any prior inventory or claiming no additions.
4. If a source identity changed, compute its source/location delta first. Preserve reviewed entries only when both identities are unchanged.
5. Inventory only installed supported mods and compare them with the tracked runtime JSON/CSV source state.
6. Preserve translation keys, placeholders, control codes, identifiers, and runtime behavior.
7. Update payload entry counts and matching C# expected constants.
8. When managed routes changed, regenerate bindings from a complete supported-mod snapshot. Build once, then run `Validate-Continuation.ps1`; add `-VerifyGeneratedBindings` when that complete snapshot is available.
9. After the signed release commit exists, refresh the continuation contract:

```powershell
python tools/update_continuation_state.py --release-commit <full-release-commit>
```

10. Run `Validate-Continuation.ps1` again and commit the refreshed continuation state separately. Never claim the older canonical checkpoint contains post-r30 corrections.

Keep inspection data and generated intermediates outside this repository. Publish only title-specific bridge source, approved runtime data and assets, canonical Parr0t release metadata, and the continuation contract.
