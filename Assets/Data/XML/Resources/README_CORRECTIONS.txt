QUIZ & QUEST — RESOURCES PACKAGE (CORRECTED)
===========================================
This is a full copy of the supplied Resources tree. Original Unity .meta files and
existing asset filenames have been retained to avoid breaking GUID-based Unity references.

CORRECTED
1. Areas/XML/Areas.xml.xml had been an accidental copy of the XSD schema.
   Reconstructed one EnglishZone Area record from verified existing assets and
   LevelPathCatalog/EnglishZone data. Only English is included because other
   zones have no battle/Questions/Enemies XML in this archive. SceneId=Map_1,
   ThemeId=EnglishFantasy, BaseDifficulty=1 are explicit project assumptions.
2. Fixed xsi:noNamespaceSchemaLocation values to relative paths pointing to
   the actual shipped schema filenames. Existing XSD file names kept unchanged.
3. Save/XML/Save.xml.xml example level now uses Id=main_001, AreaId=english
   to match LevelPathCatalog. No save-game progress was overwritten or migrated.
4. Added Levels/XSD/LevelPathCatalog.xsd.txt, validating the catalogue's
   structure and unique IDs. Python cross-file checks validated its Requires
   references and absence of cycles.

PRESERVED ON PURPOSE / STILL NEEDS GAMEPLAY DECISIONS
- Levels/LevelPathCatalog.xml side_01 and side_02 are catalogue placeholders,
  NOT playable. No battle stages, mini-boss enemy or reward definitions were
  supplied, so none were invented.
- Enemies/XML/... Role values (AssassinPriority, Standard, Boss) represent AI
  target behavior, not the six archetype classes. These values were NOT
  silently rewritten. C# must distinguish combat archetype from AI role if
  both are needed.
- Ability Defense_DodgePartial Effect Value=50 and varying Hero Defense
  DamageTakenPercent values (25,40,35,50) need an explicit override rule.
  Values were left intact. Recommend Hero.Defense as per-hero final incoming
  damage percentage; Ability is generic reaction template, not an additional
  stacked shield.
- For Undead: Normal_UndeadPoison has Turns=4 while description says 4-5;
  kept 4 as actual data. DurationTurns=4 on hero's revive ability versus
  UntilDeathOrRevive=1 in ability is ambiguous. Not changed automatically.
- The active LevelProgressSystem's runtime save is QuizQuestSave, whereas
  Save/XML/Save.xml.xml is a SaveData TEMPLATE describing future profile,
  inventory and statistics. These are NOT interchangeable. Do not copy the
  SaveData template over Application.persistentDataPath/Save.xml, and do not
  swap your current save reader without C# migration logic.
- This bundle is data and schemas; it does not automatically create Unity
  prefab registry entries for PF_Enemy_* or PF_Hero_* IDs.
- The source uses *.xml.xml names for many assets. They remain unchanged
  intentionally; changing their resource paths requires updating DataManager
  and other Resources.Load paths. Unity will create a .meta for the NEW XSD
  when imported.
- XML schema validation is not game-balance validation. No balance changes,
  question wording rewrites or assumed missing content were made.

VALIDATION
All 11 XML documents passed their matching XSD schemas; all cross-file IDs
checked in the script passed. 10 zones, 50 main levels, 2 catalogue-only
English side levels, 5 implemented English battle levels, 15 stages,
4 English enemy definitions, 7 hero/class definitions, 125 questions.

INSTALL
Back up Assets/Data/XML/Resources first. Merge only the XML data and schemas
into Assets/Data/XML/Resources/ without deleting other files. Keep existing .meta
files. After Unity imports, verify DataManager/level loaders before replacing
any runtime save format.
