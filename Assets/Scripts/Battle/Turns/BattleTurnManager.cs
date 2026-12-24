using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Combat V3: preserves hero turns; adds XML enemy AI, timed defense and Hero Dodge/Counter.
public class BattleTurnManager : MonoBehaviour
{
    [Header("Existing Scene Systems")]
    [SerializeField] private BattleStageManager stageManager;
    [SerializeField] private BattleHeroesSpawner heroSpawner;
    [SerializeField] private StageEnemySpawner enemySpawner;
    [SerializeField] private BattleManaManager manaManager;
    [SerializeField] private BattleAbilityCatalog abilityCatalog;
    [SerializeField] private QuizBattleItemController itemController;

    [Header("Attack Destinations (scene Transforms)")]
    [SerializeField] private Transform defaultHeroAttackPoint;
    [SerializeField] private Transform defaultEnemyAttackPoint;
    [SerializeField] private Transform[] heroAttackPoints = new Transform[3];
    [SerializeField] private Transform[] enemyAttackPoints = new Transform[4];

    [Header("Hero Attack Movement")]
    [Header("Melee Distance Per Hero Class (Unity units)")]
    [SerializeField, Min(0.1f)] private float heroMeleeDistance = 1f;
    [SerializeField, Min(0.1f)] private float tankMeleeDistance = 1f;
    [SerializeField, Min(0.1f)] private float assassinMeleeDistance = 1f;
    [Tooltip("Applies only if Mage is removed from Ranged Hero Classes.")]
    [SerializeField, Min(0.1f)] private float mageMeleeDistance = 1f;
    [SerializeField, Min(0.1f)] private float healerMeleeDistance = 1f;
    [SerializeField, Min(0.1f)] private float undeadMeleeDistance = 1f;
    [SerializeField, Min(0.1f)] private float druidMeleeDistance = 1f;
    [Tooltip("Shared position for ranged hero attacks (for example Mage).")]
    [SerializeField] private Transform rangedHeroAttackPoint;
    [Tooltip("Hero class names that use the shared ranged point for normal attacks.")]
    [SerializeField] private string[] rangedHeroClasses = { "Mage" };
    [Tooltip("Enemy classes that cast fireballs and wait at range for counterattacks.")]
    [SerializeField] private string[] rangedEnemyClasses = { "Sorcerer", "Shaman" };

    [Header("Fireballs")]
    [SerializeField] private BattleFireball.Settings fireball = new BattleFireball.Settings();
    private readonly List<BattleFireball> flying = new List<BattleFireball>();

    [Header("Enemy Attack Movement - Distance Per Enemy Class (Unity units)")]
    [SerializeField, Min(0.1f)] private float bruteAttackDistance = 4f;
    [SerializeField, Min(0.1f)] private float berserkerAttackDistance = 4f;
    [SerializeField, Min(0.1f)] private float banditAttackDistance = 4f;
    [SerializeField, Min(0.1f)] private float tricksterAttackDistance = 4f;
    [SerializeField, Min(0.1f)] private float sorcererAttackDistance = 4f;
    [SerializeField, Min(0.1f)] private float shamanAttackDistance = 4f;
    [SerializeField, Min(0.1f)] private float defaultEnemyClassAttackDistance = 4f;

    [Header("Combat V2 - assign in Inspector")]
    [SerializeField] private BattleCombatCatalog combatCatalog;
    [SerializeField] private BattleQuestionBank questionBank;
    [SerializeField] private BattleQuestionPanel questionPanel;
    [SerializeField] private BattleHeroActionPanel actionPanel;
    [SerializeField] private BattleTargetSelector targetSelector;
    [SerializeField] private BattleEnemyOutlineHighlighter enemyOutlineHighlighter;
    public BattleEnemyOutlineHighlighter TargetHighlights => enemyOutlineHighlighter;
    public BattleHeroActionPanel HeroActions => actionPanel;
    [SerializeField] private BattleReactionPanel reactionPanel;
    [SerializeField, Min(0.1f)] private float defenseReactionSeconds = 1.75f;
    // Question difficulty is based on the selected level in GameManager.
    // No manual difficulty value is needed in the Inspector.
    private int CurrentQuestionLevel => GameManager.Instance != null
        ? Mathf.Clamp(GameManager.Instance.SelectedLevel, 1, 5)
        : 1;
    [SerializeField, Min(0.1f)] private float reactionDuration = 0.45f;

    [Header("Dodge Damage Reduction")]
    [Tooltip("Percentage of normal damage enemies take when their random Dodge succeeds. Heroes use their own Defense.DamageTakenPercent from Heroes XML.")]
    [SerializeField, Range(0, 100)] private int enemyDodgeDamageTakenPercent = 50;

    [Header("Turn Queue")]
    [SerializeField, Min(1)] private int previewTurnCount = 15;
    [SerializeField, Min(1)] private int refillAfterPlayed = 6;
    [SerializeField] private bool logTurns = true;

    // An affected enemy skips its next turn once, then is cleared.
    // The Druid copies the selected teammate directly; no separate model references required.

    private readonly HashSet<BattleUnit> blockedEnemies = new HashSet<BattleUnit>();
    // Runtime ability effects; never rewrite base XML combat stats.
    private readonly Dictionary<BattleUnit, (int reduction, int hits)> shields = new();
    private readonly HashSet<BattleUnit> wildStrikeUsed = new();
    private readonly HashSet<BattleUnit> shapeshiftReady = new();
    private static readonly BattleAbilityCatalog.Ability WildStrike = new()
    {
        Id = "Wild_Strike", Effect = "WildStrike", Scope = "SingleEnemy",
        PowerPercent = BattleCombatStats.WildStrikePercent, MaxTargets = 1
    };

    private bool CanCopyAlly(BattleUnit actor) => heroes.Exists(h => h && h.IsAlive &&
        h != actor && h.GetComponent<BattleCombatStats>().ClassName != "Druid");

    private readonly Dictionary<BattleUnit, int> nextActionDamageBuff = new Dictionary<BattleUnit, int>();
    private readonly Dictionary<BattleUnit, int> poisonTurns = new();
    private readonly HashSet<BattleUnit> weakenedBosses = new();
    private readonly HashSet<BattleUnit> revived = new();
    private readonly HashSet<BattleUnit> armedRevive = new HashSet<BattleUnit>();
    private readonly Dictionary<BattleUnit, int> revivePercent = new Dictionary<BattleUnit, int>();
    public int ActiveRevivePercent(BattleUnit unit) =>
        unit != null && unit.IsAlive && armedRevive.Contains(unit) &&
        revivePercent.TryGetValue(unit, out int percent) ? percent : 0;
    private int reviveActivations;
    private BattleUnit tauntingTank;
    private int tauntAttacks;
    private readonly List<BattleUnit> heroes = new List<BattleUnit>();
    private readonly List<BattleUnit> enemies = new List<BattleUnit>();
    private readonly Queue<BattleUnit> upcomingTurns = new Queue<BattleUnit>();
    private BattleTurnOrderUI turnOrder;
    private BattleUnit currentActor;
    private readonly List<BattleUnit> playedTurns = new List<BattleUnit>();
    private readonly HashSet<BattleUnit> heroPlayedInCycle = new HashSet<BattleUnit>();
    private readonly HashSet<BattleUnit> enemyPlayedInCycle = new HashSet<BattleUnit>();

    private TeamBag heroBag;
    private TeamBag enemyBag;
    private BattleUnit.Side? scheduledLastSide;
    private int scheduledStreak;
    private BattleUnit.Side? playedLastSide;
    private int playedStreak;
    private int turnsSinceRefill;
    private Coroutine running;

    public int UpcomingCount => upcomingTurns.Count;
    public int PlayedCount => playedTurns.Count;
    public bool IsRunning => running != null;

    private void Awake()
    {
        turnOrder = FindFirstObjectByType<BattleTurnOrderUI>(FindObjectsInactive.Include);
        if (turnOrder != null) turnOrder.Hide();
        if (stageManager == null) stageManager = FindFirstObjectByType<BattleStageManager>();
        if (heroSpawner == null) heroSpawner = FindFirstObjectByType<BattleHeroesSpawner>();
        if (enemySpawner == null) enemySpawner = FindFirstObjectByType<StageEnemySpawner>();
        if (manaManager == null) manaManager = FindFirstObjectByType<BattleManaManager>();
        if (abilityCatalog == null) abilityCatalog = FindFirstObjectByType<BattleAbilityCatalog>();
        if (combatCatalog == null) combatCatalog = FindFirstObjectByType<BattleCombatCatalog>();
        if (questionBank == null) questionBank = FindFirstObjectByType<BattleQuestionBank>();
        if (questionPanel == null) questionPanel = FindFirstObjectByType<BattleQuestionPanel>();
        if (actionPanel == null) actionPanel = FindFirstObjectByType<BattleHeroActionPanel>();
        if (targetSelector == null) targetSelector = FindFirstObjectByType<BattleTargetSelector>();
        if (enemyOutlineHighlighter == null) enemyOutlineHighlighter = GetComponent<BattleEnemyOutlineHighlighter>();
        if (reactionPanel == null) reactionPanel = FindFirstObjectByType<BattleReactionPanel>();
        if (itemController == null) itemController = FindFirstObjectByType<QuizBattleItemController>();
        if (itemController == null) itemController = gameObject.AddComponent<QuizBattleItemController>();
    }

    private void OnEnable()
    {
        if (stageManager != null)
        {
            stageManager.OnBattleStarted += StartStageTurns;
            stageManager.OnBattleEnded += StopStageTurns;
            stageManager.OnLevelCompleted += CelebrateHeroes;
        }
    }

    private void Start()
    {
        // SpawnHeroes is idempotent, regardless of which Start runs first.
        if (heroSpawner != null)
        {
            heroSpawner.SpawnHeroes();
            var party = new List<BattleUnit>(3);
            for (int i = 0; i < 3; i++)
            {
                var actor = heroSpawner.GetSpawnedHero(i);
                if (actor != null) party.Add(PrepareUnit(actor, BattleUnit.Side.Hero, i));
            }
            FindFirstObjectByType<BattleHeroLives>(FindObjectsInactive.Include)?.Bind(party, GameManager.Instance?.Data, this);
        }

        if (stageManager != null && stageManager.IsInBattle)
            StartStageTurns(stageManager.CurrentStage + 1);
    }

    private void OnDisable()
    {
        if (stageManager != null)
        {
            stageManager.OnBattleStarted -= StartStageTurns;
            stageManager.OnBattleEnded -= StopStageTurns;
            stageManager.OnLevelCompleted -= CelebrateHeroes;
        }
        StopStageTurns(0);
    }

    private bool defeated;

    private void Update()
    {
        if (defeated) return;
        // Check after all synchronous death handlers, including the Undead revive.
        if (stageManager && stageManager.IsInBattle && heroes.Count > 0 && !HasAlive(heroes))
        {
            defeated = true;
            foreach (var enemy in enemies)
                if (enemy && enemy.IsAlive)
                    enemy.Animation?.SetMotion(BattleCharacterAnimator.Motion.Victory);
            if (running != null) StopCoroutine(running);
            running = null;
            CancelFireballs();
            ClearTurnOrder();
            actionPanel?.Hide();
            targetSelector?.Close();
            questionPanel?.CloseWithoutResult();
            reactionPanel?.Hide();
            itemController?.Hide();
            enemyOutlineHighlighter?.ClearAll();
            BattleGameOver.Show(actionPanel);
            return;
        }
        // Walking animation while CenterBattleScene moves between stages.
        if (running != null || stageManager == null || stageManager.IsLevelComplete || heroSpawner == null)
            return;
        BattleStageMovement stageMovement = stageManager.GetComponent<BattleStageMovement>();
        bool walking = stageMovement != null && stageMovement.IsMoving;
        for (int i = 0; i < 3; i++)
        {
            GameObject hero = heroSpawner.GetSpawnedHero(i);
            if (hero == null) continue;
            BattleUnit unit = hero.GetComponent<BattleUnit>();
            if (unit != null && !unit.IsAlive) continue;
            var anim = hero.GetComponent<BattleCharacterAnimator>();
            if (anim == null) anim = hero.AddComponent<BattleCharacterAnimator>();
            var state = walking ? BattleCharacterAnimator.Motion.Walking : BattleCharacterAnimator.Motion.Idle;
            if (anim.Current != state)
            {
                anim.SetMotion(state);
                if (walking) anim.MatchRunSpeed(stageMovement.MoveSpeed);
            }
        }
    }

    private void CelebrateHeroes(int completedLevelId)
    {
        if (heroSpawner == null) return;
        for (int i = 0; i < 3; i++)
        {
            GameObject hero = heroSpawner.GetSpawnedHero(i);
            if (hero == null) continue;
            BattleUnit unit = hero.GetComponent<BattleUnit>();
            if (unit == null || !unit.IsAlive) continue;
            unit.Animation?.SetMotion(BattleCharacterAnimator.Motion.Victory);
        }
    }

    private void StartStageTurns(int stageId)
    {
        if (turnOrder == null) turnOrder = FindFirstObjectByType<BattleTurnOrderUI>(FindObjectsInactive.Include);
        StopStageTurns(stageId);
        if (heroSpawner == null || enemySpawner == null)
        {
            Debug.LogError("BattleTurnManager: Missing spawner reference!", this);
            return;
        }

        for (int i = 0; i < 3; i++)
        {
            GameObject actor = heroSpawner.GetSpawnedHero(i);
            if (actor != null) AddUnit(actor, BattleUnit.Side.Hero, i, heroes);
        }

        GameObject[] spawnedEnemies = enemySpawner.GetAliveEnemies();
        for (int i = 0; i < spawnedEnemies.Length; i++)
            AddUnit(spawnedEnemies[i], BattleUnit.Side.Enemy, i, enemies);

        // Shared party mana: initialize once per level, preserve across stages.
        manaManager?.InitializeForParty(heroes);

        enemyOutlineHighlighter?.RegisterEnemies(enemies);
        itemController?.SetTeams(heroes, enemies);

        if (heroes.Count == 0 || enemies.Count == 0)
        {
            Debug.LogWarning("BattleTurnManager: Cannot start without both teams.", this);
            return;
        }

        ResetScheduleFromPlayed();
        FillUpcoming(Mathf.Max(1, previewTurnCount));
        if (logTurns) Debug.Log($"Stage {stageId}: {heroes.Count} heroes, {enemies.Count} enemies, {upcomingTurns.Count} future turns.", this);
        running = StartCoroutine(TurnLoop());
    }

    private BattleUnit PrepareUnit(GameObject actor, BattleUnit.Side side, int slot)
    {
        BattleUnit unit = actor.GetComponent<BattleUnit>();
        if (unit == null) unit = actor.AddComponent<BattleUnit>();
        unit.Initialize(side, slot);
        if (combatCatalog != null)
        {
            string id = actor.name;
            string prefab = actor.name;
            if (side == BattleUnit.Side.Hero)
            {
                HeroSelectionSlot selection = GameManager.Instance?.GetSelectedHero(slot);
                if (selection != null) { id = selection.HeroId; prefab = selection.Prefab != null ? selection.Prefab.name : id; }
            }
            else
            {
                var identity = actor.GetComponent<BattleSpawnIdentity>();
                if (identity != null) { id = identity.PrefabName; prefab = identity.PrefabName; }
            }
            // Hero HP persists across stages. Enemy prefabs spawn fresh per stage.
            BattleCombatStats existing = actor.GetComponent<BattleCombatStats>();
            if (existing == null || string.IsNullOrEmpty(existing.DefinitionId))
                combatCatalog.Configure(unit, id, prefab);
        }
        return unit;
    }

    private void AddUnit(GameObject actor, BattleUnit.Side side, int slot, List<BattleUnit> team)
    {
        var unit = PrepareUnit(actor, side, slot);
        unit.OnDied -= OnUnitDied;
        unit.OnDied += OnUnitDied;
        var move = actor.GetComponent<BattleCharacterMovement>();
        if (move == null) move = actor.AddComponent<BattleCharacterMovement>();
        move.CaptureHome();
        // Druid's Hero_ prefab can be imported/locked; configure visuals on the
        // SPAWNED instance, without editing its Armature/Body hierarchy.
        if (side == BattleUnit.Side.Hero)
        {
            BattleCombatStats stats = actor.GetComponent<BattleCombatStats>();
            if (stats != null && string.Equals(stats.ClassName, "Druid", StringComparison.OrdinalIgnoreCase))
            {
                BattleDruidVisual visual = actor.GetComponent<BattleDruidVisual>();
                if (visual == null) visual = actor.AddComponent<BattleDruidVisual>();
                visual.Configure();
            }
        }
        team.Add(unit);
    }

    private IEnumerator TurnLoop()
    {
        while (stageManager != null && stageManager.IsInBattle)
        {
            if (enemies.Exists(e => e && e.TryGetComponent<MutationKingSpells>(out var king) && king.Transforming))
            {
                yield return null;
                continue;
            }
            if (!HasAlive(heroes) || !HasAlive(enemies))
                break;

            if (upcomingTurns.Count == 0) FillUpcoming(Mathf.Max(1, previewTurnCount));
            if (upcomingTurns.Count == 0) break;
            BattleUnit actor = upcomingTurns.Dequeue();
            if (actor == null || !actor.IsAlive) continue;
            // Never execute more than two consecutive turns from one team.
            if (playedLastSide.HasValue &&
                playedLastSide.Value == actor.Team &&
                playedStreak >= 2)
            {
                upcomingTurns.Clear();
                ResetScheduleFromPlayed();
                FillUpcoming(Mathf.Max(1, previewTurnCount));
                continue;
            }
            currentActor = actor;
            if (turnOrder != null) turnOrder.Show(actor, upcomingTurns);
            if (logTurns) Debug.Log($"Turn {playedTurns.Count + 1}: {actor.Team} [{actor.Slot + 1}] {actor.name}", this);

            if (actor.Team == BattleUnit.Side.Hero)
            {
                actionThreat.Remove(actor);
                yield return HeroTurn(actor);
            }
            else
            {
                TickPoison(actor);
                if (!stageManager.IsInBattle) break;
                if (!actor || !actor.IsAlive) continue;
                if (!blockedEnemies.Remove(actor)) yield return EnemyTurn(actor);
            }

            if (!stageManager.IsInBattle) break;
            if (actor == null || !actor.IsAlive) continue;
            playedTurns.Add(actor);
            RecordPlayed(actor);
            // One free item may grant a specific ally another scheduled turn.
            BattleUnit extra = itemController != null ? itemController.ConsumeExtraTurn() : null;
            if (extra != null && extra.IsAlive) InsertExtraHeroTurn(extra);
            turnsSinceRefill++;
            if (turnsSinceRefill >= Mathf.Max(1, refillAfterPlayed))
            {
                turnsSinceRefill = 0;
                FillUpcoming(Mathf.Max(1, previewTurnCount));
            }
        }
        ClearTurnOrder();
        running = null;
    }

    // Cancel in target selection goes back to the hero action menu instead of ending the turn.
    // Only normal attacks consume Arcane Empowerment.
    private IEnumerator HeroTurn(BattleUnit actor)
    {
        if (actionPanel == null || targetSelector == null || questionBank == null || questionPanel == null)
        {
            Debug.LogError("Combat V2 UI dependencies are missing", this);
            yield break;
        }
        BattleCombatStats attacker = actor.GetComponent<BattleCombatStats>();
        if (attacker == null) { Debug.LogError("Hero XML stats not found", actor); yield break; }
        if (!questionBank.HasQuestions(attacker.Knowledge))
        {
            Debug.LogWarning($"No questions for {attacker.Knowledge}. This hero's attack is unavailable until the correct XML bank is supplied.", actor);
            yield break;
        }

        enemyOutlineHighlighter?.SetHoverEnabled(true);
        while (stageManager.IsInBattle && actor.IsAlive)
        {
            string effectiveClass = attacker.ActiveClass;
            BattleAbilityCatalog.Ability special = abilityCatalog != null ? abilityCatalog.GetForClass(effectiveClass) : null;
            if (special?.Effect == "Transform" && !CanCopyAlly(actor)) special = WildStrike;
            int manaCost = special != null ? AbilityCost(actor, special) : 0;
            bool canAbility = special != null && IsSupportedAbility(special) && manaManager != null &&
                              manaManager.CanSpendMana(manaCost) && IsAbilityUsable(actor, special);

            itemController?.SetPhase(QuizBattleItemController.Phase.HeroDecision, actor);
            bool chosen = false, attack = false, useAbility = false;
            HeroDefinition activeHero = null;
            GameManager.Instance?.Data?.Heroes.TryGetValue(attacker.DefinitionId, out activeHero);
            QuestTutorial.Combat("03   /   Your turn", "Choose Attack for your first strike. You can also spend mana on an available ability.");
            actionPanel.Show(effectiveClass,
                () => { chosen = true; attack = true; },
                () => { chosen = true; useAbility = true; },
                () => { chosen = true; }, canAbility, activeHero);
            while (!chosen && stageManager.IsInBattle && actor.IsAlive) yield return null;
            actionPanel.Hide();
            itemController?.SetPhase(QuizBattleItemController.Phase.None, null);
            if (!actor.IsAlive || !stageManager.IsInBattle) yield break;

            // Pass is an explicit action and ends the current hero turn.
            if (!attack && !useAbility)
            {
                QuestTutorial.HideCombat();
                yield break;
            }

            if (useAbility)
            {
                if (!canAbility) continue;
                abilitySelectionCancelled = false;
                yield return ExecuteSpecialAbility(actor, attacker, special, manaCost);
                if (abilitySelectionCancelled && stageManager.IsInBattle && actor.IsAlive)
                {
                    // No mana was spent: the player cancelled target selection.
                    continue;
                }
                yield break;
            }

            var targets = new List<BattleUnit>();
            foreach (BattleUnit e in enemies) if (e != null && e.IsAlive) targets.Add(e);
            if (targets.Count == 0) yield break;
            bool targetFinished = false;
            List<BattleUnit> selected = null;
            int maxTargets = string.Equals(effectiveClass, "Mage", StringComparison.OrdinalIgnoreCase) ? 3 : 1;
            Action<List<BattleUnit>> onTargetsChanged =
                current => enemyOutlineHighlighter?.SetSelectedTargets(current);
            targetSelector.OnSelectionChanged += onTargetsChanged;
            enemyOutlineHighlighter?.SetHoverEnabled(true);
            QuestTutorial.Combat("04   /   Take aim", maxTargets > 1
                ? "Select up to three enemies, then confirm your targets."
                : "Select an enemy to attack. Cancel to choose a different action.");
            targetSelector.Begin(targets, maxTargets, result => { selected = result; targetFinished = true; });
            while (!targetFinished && stageManager.IsInBattle && actor.IsAlive) yield return null;
            targetSelector.OnSelectionChanged -= onTargetsChanged;
            targetSelector.Close();
            if (selected != null) enemyOutlineHighlighter?.SetSelectedTargets(selected);
            else enemyOutlineHighlighter?.ClearSelectedTargets();

            if (!actor.IsAlive || !stageManager.IsInBattle) yield break;
            if (selected == null || selected.Count == 0)
            {
                // Cancel: go back to Attack / Ability / Pass without losing the turn.
                enemyOutlineHighlighter?.ClearSelectedTargets();
                continue;
            }

            BattleQuestionBank.Question q = questionBank.DrawForLevel(attacker.Knowledge, CurrentQuestionLevel);
            if (q == null) { enemyOutlineHighlighter?.ClearSelectedTargets(); yield break; }
            // Commit the attack after target selection, before presenting the question.
            int turnBuff = ConsumeAttackBuff(actor);
            if (shapeshiftReady.Remove(actor)) turnBuff += BattleCombatStats.ShapeshiftBonus;
            bool answered = false, correct = false;
            questionPanel.Show(q, value => { correct = value; answered = true; });
            itemController?.BeginQuestion(actor);
            while (!answered && stageManager.IsInBattle && actor.IsAlive) yield return null;
            questionPanel.CloseWithoutResult();
            itemController?.SetPhase(QuizBattleItemController.Phase.None, null);
            enemyOutlineHighlighter?.ClearSelectedTargets();
            enemyOutlineHighlighter?.SetHoverEnabled(true);
            if (!correct || !actor.IsAlive || !stageManager.IsInBattle)
            {
                Debug.Log($"Question {q.Id}: incorrect, hero turn ends without attack", this);
                yield break;
            }

            float itemMultiplier = itemController != null ? itemController.ConsumeNextDamageMultiplier(actor) : 1f;
            yield return AnimateAndStrike(actor, selected, turnBuff + ClassSynergyBonus(actor), itemMultiplier);
            enemyOutlineHighlighter?.SetHoverEnabled(true);
            yield break;
        }
        actionPanel.Hide();
        itemController?.SetPhase(QuizBattleItemController.Phase.None, null);
    }

    private bool abilitySelectionCancelled;

    // Class synergy uses the original class. Druids cannot grant it by transforming.
    private int ClassSynergyBonus(BattleUnit actor)
    {
        if (heroes.Count != 3 || actor == null) return 0;
        string sameClass = null;
        foreach (BattleUnit hero in heroes)
        {
            if (hero == null || !hero.IsAlive) return 0;
            BattleCombatStats stats = hero.GetComponent<BattleCombatStats>();
            if (stats == null) return 0;
            string heroClass = stats.ClassName;
            if (!PartySynergy.EligibleClass(heroClass)) return 0;
            if (sameClass == null) sameClass = heroClass;
            else if (!string.Equals(sameClass, heroClass, StringComparison.OrdinalIgnoreCase)) return 0;
        }
        return PartySynergy.DamageBonus;
    }

    private int ConsumeAttackBuff(BattleUnit actor)
    {
        if (!nextActionDamageBuff.TryGetValue(actor, out int bonus)) return 0;
        nextActionDamageBuff.Remove(actor);
        return bonus;
    }

    private static bool IsSupportedAbility(BattleAbilityCatalog.Ability ability)
    {
        if (ability == null) return false;
        switch (ability.Effect)
        {
            case "WildStrike": case "BlockAttack": return ability.Scope == "SingleEnemy";
            case "Shield": case "Heal": case "Transform": return ability.Scope == "SingleAlly";
            case "Taunt": return ability.Scope == "Self";
            case "Resurrect": return ability.Scope == "SingleAlly";
            case "Buff": return ability.Scope == "AllAllies";
            default: return false;
        }
    }

    private int AbilityCost(BattleUnit actor, BattleAbilityCatalog.Ability ability)
    {
        return ability.ManaCost + reviveActivations * ability.ManaEscalationPerUse;
    }

    private bool IsAbilityUsable(BattleUnit actor, BattleAbilityCatalog.Ability ability)
    {
        if (ability.Effect == "Resurrect")
        {
            return heroes.Exists(CanArmPact);
        }
        // A successful Transform is the ONE transformation allowed this stage.
        // A failed transformation can be retried.
        if (ability.Effect == "Transform" && actor.GetComponent<BattleCombatStats>().ActiveClass != "Druid") return false;
        if (ability.Effect == "Transform")
            return CanCopyAlly(actor);
        if (ability.Effect == "WildStrike" && wildStrikeUsed.Contains(actor)) return false;
        if (ability.Scope == "SingleEnemy")
        {
            foreach (BattleUnit e in enemies) if (e != null && e.IsAlive) return true;
            return false;
        }
        if (ability.Scope == "SingleAlly")
        {
            foreach (BattleUnit h in heroes) if (h != null && h.IsAlive) return true;
            return false;
        }
        return true;
    }

    private static string AbilityTitle(BattleAbilityCatalog.Ability ability)
    {
        switch (ability.Effect)
        {
            case "BlockAttack": return "Shadow Strike";
            case "Shield": return "Shield";
            case "Taunt": return "Taunt";
            case "Buff": return "Arcane Empowerment";
            case "Heal": return "Healing Light";
            case "Resurrect": return "Death Pact";
            case "Transform": return "Shapeshift";
            default: return ability.Id.Replace('_', ' ');
        }
    }

    private static string AbilityDescription(BattleAbilityCatalog.Ability ability)
    {
        switch (ability.Effect)
        {
            case "WildStrike": return $"Strike one enemy for {ability.PowerPercent}% damage. Once per wave.";
            case "BlockAttack": return "Strike for base damage. Skip one enemy turn or halve the next boss attack.";
            case "Shield": return $"Protect yourself or an ally. Reduce the next {ability.Duration} hits by {ability.PowerPercent}%. Recasting refreshes the shield.";
            case "Taunt": return "Draw the next two enemy attacks and raise armor to 30%.";
            case "Buff": return $"Boost everyone's next normal attack by {ability.PowerPercent}%. Confirm to use.";
            case "Heal": return $"Choose an ally. Restore {ability.PowerPercent}% of its maximum HP.";
            case "Resurrect": return $"Protect yourself or an ally until defeated. Revive at {ability.PowerPercent}% HP once per hero per level.";
            case "Transform": return "Copy a non-Druid ally for this wave. Your next normal attack gains 35% damage.";
            default: return "Choose a target or confirm to activate this ability.";
        }
    }

    private IEnumerator ExecuteSpecialAbility(BattleUnit actor, BattleCombatStats attacker,
        BattleAbilityCatalog.Ability ability, int cost)
    {
        // All abilities show their description before committing and spending Mana.
        List<BattleUnit> selected = new List<BattleUnit>();
        bool resurrect = ability.Effect == "Resurrect";
        bool requiresTargetSelection = resurrect ||
            ability.Scope == "SingleEnemy" || ability.Scope == "SingleAlly";
        string abilityTitle = AbilityTitle(ability);
        string abilityDescription = AbilityDescription(ability) + $"  Mana: {cost}";

        if (!requiresTargetSelection)
        {
            // Self and group abilities display information, then ask for confirmation.
            bool finished = false;
            bool accepted = false;
            QuestTutorial.Combat("04   /   Ability", "Read the ability description, then confirm or cancel to change your action.");
            targetSelector.BeginInformation(result =>
            {
                accepted = result != null;
                finished = true;
            }, abilityTitle, abilityDescription);
            while (!finished && stageManager.IsInBattle && actor.IsAlive) yield return null;
            targetSelector.Close();
            if (!accepted || !actor.IsAlive || !stageManager.IsInBattle)
            {
                abilitySelectionCancelled = !accepted && actor.IsAlive && stageManager.IsInBattle;
                yield break;
            }
            if (ability.Scope == "Self") selected.Add(actor);
        }
        else
        {
            List<BattleUnit> candidates = new List<BattleUnit>();
            List<BattleUnit> source = ability.Scope == "SingleEnemy" && !resurrect ? enemies : heroes;
            foreach (BattleUnit unit in source)
            {
                if (unit == null || !unit.IsAlive) continue;
                if (resurrect && !CanArmPact(unit)) continue;
                if (ability.Effect == "Transform" &&
                    (unit == actor || string.Equals(unit.GetComponent<BattleCombatStats>().ClassName,
                        "Druid", StringComparison.OrdinalIgnoreCase))) continue;
                candidates.Add(unit);
            }
            if (candidates.Count == 0) yield break;
            bool finished = false;
            List<BattleUnit> chosenTargets = null;
            bool selectingAlly = resurrect || ability.Scope == "SingleAlly";
            if (selectingAlly) enemyOutlineHighlighter?.BeginAllyTargeting(candidates);
            Action<List<BattleUnit>> highlight = current =>
                enemyOutlineHighlighter?.SetSelectedTargets(current);
            targetSelector.OnSelectionChanged += highlight;
            QuestTutorial.Combat("04   /   Ability", selectingAlly ? "Select an ally for this ability." : "Select an enemy for this ability.");
            targetSelector.Begin(candidates, 1, result => { chosenTargets = result; finished = true; },
                abilityTitle, abilityDescription);
            while (!finished && stageManager.IsInBattle && actor.IsAlive) yield return null;
            targetSelector.OnSelectionChanged -= highlight;
            targetSelector.Close();
            if (selectingAlly) enemyOutlineHighlighter?.EndAllyTargeting();
            else enemyOutlineHighlighter?.ClearSelectedTargets();
            if (chosenTargets == null || chosenTargets.Count == 0 || !actor.IsAlive || !stageManager.IsInBattle)
            {
                abilitySelectionCancelled = chosenTargets == null && actor.IsAlive && stageManager.IsInBattle;
                yield break;
            }
            selected = chosenTargets;
        }

        BattleQuestionBank.Question q = questionBank.DrawForLevel(attacker.Knowledge, CurrentQuestionLevel);
        if (q == null) yield break;
        if (manaManager == null || !manaManager.SpendMana(cost)) yield break;
        bool answered = false, correct = false;
        questionPanel.Show(q, value => { correct = value; answered = true; });
        itemController?.BeginQuestion(actor);
        while (!answered && stageManager.IsInBattle && actor.IsAlive) yield return null;
        questionPanel.CloseWithoutResult();
        itemController?.SetPhase(QuizBattleItemController.Phase.None, null);
        if (!answered || !actor.IsAlive || !stageManager.IsInBattle) yield break;
        if (!correct)
        {
            Debug.Log($"{actor.name} {ability.Id}: incorrect answer; {cost} mana spent, no effect.", actor);
            yield break;
        }

        actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Ability);
        yield return new WaitForSeconds(reactionDuration);
        if (!actor.IsAlive || !stageManager.IsInBattle) yield break;
        ApplySpecial(actor, attacker, ability, selected.Count > 0 ? selected[0] : null);
        if (actor.IsAlive) actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
    }

    private void ApplySpecial(BattleUnit actor, BattleCombatStats attacker,
        BattleAbilityCatalog.Ability ability, BattleUnit target)
    {
        switch (ability.Effect)
        {
            case "WildStrike":
                if (target && target.IsAlive && wildStrikeUsed.Add(actor))
                    target.GetComponent<BattleCombatStats>().TakeDamage(
                        Mathf.RoundToInt(attacker.Damage * ability.PowerPercent / 100f), source: actor);
                break;
            case "BlockAttack":
                if (target != null && target.IsAlive)
                {
                    ShadowStrike(target, attacker.Damage, actor);
                }
                break;
            case "Shield":
                if (target != null && target.IsAlive)
                {
                    GrantShield(target, ability);
                }
                break;
            case "Taunt":
                StartTaunt(actor, ability.Duration);
                break;
            case "Buff":
                foreach (BattleUnit ally in heroes)
                    if (ally != null && ally.IsAlive)
                        nextActionDamageBuff[ally] = ability.PowerPercent;
                Debug.Log($"Mage buff: +{ability.PowerPercent}% on the next normal attack of each living ally.", actor);
                break;
            case "Heal":
                if (target != null && target.IsAlive)
                {
                    BattleCombatStats targetStats = target.GetComponent<BattleCombatStats>();
                    if (targetStats != null && targetStats.Heal(Mathf.RoundToInt(targetStats.MaxHp * ability.PowerPercent / 100f)) > 0)
                        actionThreat[actor] = 1.3f;
                }
                break;
            case "Resurrect":
                ArmPact(target, ability.PowerPercent);
                break;
            case "Transform":
                if (target != null && target.IsAlive)
                {
                    BattleCombatStats formStats = target.GetComponent<BattleCombatStats>();
                    if (formStats != null && !string.IsNullOrWhiteSpace(formStats.ClassName))
                    {
                        string newClass = formStats.ClassName;
                        if (!string.Equals(newClass, "Druid", StringComparison.OrdinalIgnoreCase))
                        {
                            attacker.CopyForm(formStats);
                            shapeshiftReady.Add(actor);
                            // Visual component lives on the existing Druid root; do NOT replace BattleUnit.
                            BattleDruidVisual visual = actor.GetComponent<BattleDruidVisual>();
                            if (visual != null && !visual.ApplyForm(newClass, target.gameObject))
                                Debug.LogWarning($"Druid visual for {newClass} not configured. Combat form still works.", actor);
                            else if (visual == null)
                                Debug.LogWarning("BattleDruidVisual component is missing on the spawned Druid.", actor);
                            Debug.Log($"Druid {actor.name} transformed into {newClass} for this stage; HP and knowledge unchanged.", actor);
                        }
                    }
                }
                break;
        }
    }

    private void GrantShield(BattleUnit target, BattleAbilityCatalog.Ability ability)
    {
        shields[target] = (Mathf.Clamp(ability.PowerPercent, 0, 100), Mathf.Max(1, ability.Duration));
    }

    private void StartTaunt(BattleUnit actor, int attacks)
    {
        EndTaunt();
        tauntingTank = actor;
        tauntAttacks = attacks;
        actor.GetComponent<BattleCombatStats>().Taunting = true;
    }

    private void FinishTauntAttack(BattleUnit target)
    {
        if (target == tauntingTank && tauntAttacks > 0 && --tauntAttacks == 0) EndTaunt();
    }

    private void EndTaunt()
    {
        if (tauntingTank) tauntingTank.GetComponent<BattleCombatStats>().Taunting = false;
        tauntingTank = null;
        tauntAttacks = 0;
    }

    private static BattleUnit PickWeightedHero(List<BattleUnit> candidates)
    {
        float Weight(BattleUnit hero) => hero.GetComponent<BattleCombatStats>().ActiveClass == "Tank" ? 1.6f : 1f;
        float total = 0;
        foreach (var hero in candidates) total += Weight(hero);
        float roll = UnityEngine.Random.value * total;
        foreach (var hero in candidates)
            if ((roll -= Weight(hero)) < 0) return hero;
        return candidates[candidates.Count - 1];
    }

    private bool CanArmPact(BattleUnit target) =>
        target && target.IsAlive && !armedRevive.Contains(target) && !revived.Contains(target);

    private void ArmPact(BattleUnit target, int percent)
    {
        if (!CanArmPact(target)) return;
        armedRevive.Add(target);
        revivePercent[target] = percent;
        reviveActivations++;
    }

    private static void RestoreDruid(BattleUnit hero)
    {
        if (!hero || !hero.TryGetComponent<BattleCombatStats>(out var stats) ||
            stats.ClassName != "Druid" || stats.ActiveClass == "Druid") return;
        stats.RestoreForm();
        hero.GetComponent<BattleDruidVisual>()?.RestoreOriginal();
    }

    private void ShadowStrike(BattleUnit target, int damage, BattleUnit actor)
    {
        if (target.TryGetComponent<BossCombat>(out _)) weakenedBosses.Add(target);
        else blockedEnemies.Add(target);
        target.GetComponent<BattleCombatStats>().TakeDamage(damage, source: actor);
    }

    private float ConsumeShadowPenalty(BattleUnit enemy) => weakenedBosses.Remove(enemy) ? .5f : 1f;

    private static int NormalPower(BattleCombatStats stats, int targets)
    {
        if (stats.ActiveClass == "Mage")
            return stats.Damage - 4 * (Mathf.Clamp(targets, 1, 3) - 1);
        if (stats.ActiveClass == "Assassin" && UnityEngine.Random.Range(0, 100) < 20)
            return Mathf.CeilToInt(stats.Damage * 1.5f);
        return stats.Damage;
    }

    private void BlessWeakest()
    {
        BattleCombatStats weakest = null;
        foreach (var hero in heroes)
        {
            if (!hero || !hero.IsAlive) continue;
            var stats = hero.GetComponent<BattleCombatStats>();
            if (!weakest || stats.HpPercent < weakest.HpPercent) weakest = stats;
        }
        if (weakest) weakest.Heal(5);
    }

    private void ApplyPoison(BattleCombatStats attacker, BattleUnit target)
    {
        if (attacker.ActiveClass == "Undead") poisonTurns[target] = abilityCatalog ? abilityCatalog.PoisonTurns : 3;
    }

    private void TickPoison(BattleUnit enemy)
    {
        if (!poisonTurns.TryGetValue(enemy, out int remaining)) return;
        if (remaining <= 1) poisonTurns.Remove(enemy);
        else poisonTurns[enemy] = remaining - 1;
        enemy.GetComponent<BattleCombatStats>().TakeDamage(abilityCatalog ? abilityCatalog.PoisonDamage : 5, poison: true);
    }

    private int ApplyShield(BattleUnit defender, int damage)
    {
        if (damage > 0 && defender != null && shields.TryGetValue(defender, out var shield))
        {
            int mitigated = Mathf.RoundToInt(damage * (1f - shield.reduction / 100f));
            if (shield.hits == 1) shields.Remove(defender);
            else shields[defender] = (shield.reduction, shield.hits - 1);
            Debug.Log($"Shield absorbed {damage - mitigated} damage on {defender.name}.", defender);
            return mitigated;
        }
        return damage;
    }

    private Vector3 EnemyApproachPoint(BattleUnit actor, BattleUnit target, BattleCombatStats attacker)
    {
        if (IsRangedAttacker(actor))
        {
            Transform point = rangedHeroAttackPoint != null ? rangedHeroAttackPoint : ResolveDestination(actor);
            return point != null ? point.position : actor.transform.position;
        }
        Transform heroSpawn = heroSpawner != null
            ? heroSpawner.GetSpawnPointForHero(target.Slot) : null;
        Vector3 heroPosition = heroSpawn != null
            ? heroSpawn.position : target.transform.position;
        Vector3 approach = actor.transform.position - heroPosition;
        approach.y = 0f;
        if (approach.sqrMagnitude < 0.0001f)
        {
            approach = -target.transform.forward;
            approach.y = 0f;
        }
        if (approach.sqrMagnitude < 0.0001f) approach = Vector3.right;
        if (actor.TryGetComponent<ImmortalEmperorSpells>(out var emperor))
            return target.transform.position + approach.normalized * emperor.ApproachDistance(target, approach, false);
        float distance=GetEnemyClassAttackDistance(attacker);
        if (actor.TryGetComponent<SampledBossSpells>(out var sampled))
            distance=sampled.MeleeDistance(target,approach,false,distance);
        return heroPosition + approach.normalized * distance;
    }

    private IEnumerator EnemyTurn(BattleUnit actor)
    {
        var attacker = actor.GetComponent<BattleCombatStats>();
        if (!attacker) yield break;
        var tactics = attacker.Tactics;
        var move = tactics?.Next(enemies) ?? EnemyTactics.Move.Normal;
        if (move == EnemyTactics.Move.Heal && tactics.TryHeal(enemies))
        {
            actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Ability);
            actor.GetComponent<BattleCombatFeedback>()?.ShowBossEffect("SPIRIT HEAL");
            yield return new WaitForSeconds(reactionDuration);
            if (actor && actor.IsAlive) actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
            yield break;
        }
        // A skip or redirect does not spend a charge on the original target.
        BattleUnit target = tauntAttacks > 0 && tauntingTank != null && tauntingTank.IsAlive
            ? tauntingTank : ChooseEnemyTarget(actor);
        if (target == null) yield break;
        BattleCombatStats defender = target.GetComponent<BattleCombatStats>();
        if (attacker == null || defender == null)
        {
            Debug.LogError("Enemy or targeted Hero has no XML combat stats.", this);
            yield break;
        }

        BattleCharacterMovement movement = actor.GetComponent<BattleCharacterMovement>();
        if (movement != null)
            yield return movement.ApproachCombatTarget(EnemyApproachPoint(actor, target, attacker), target.transform, false);
        if (!actor.IsAlive || !stageManager.IsInBattle || !target.IsAlive) yield break;
        actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);

        // Show the intended target before asking the player to spend a defensive item.
        if (itemController != null)
        {
            itemController.BeginEnemyPreparation(actor, target);
            while (!itemController.EnemyPreparationComplete && stageManager.IsInBattle && actor.IsAlive)
                yield return null;
            itemController.Hide();
            if (!actor.IsAlive || !stageManager.IsInBattle || !target.IsAlive) yield break;
            if (itemController.RedirectedTarget != null && itemController.RedirectedTarget.IsAlive)
            {
                target = itemController.RedirectedTarget;
                defender = target.GetComponent<BattleCombatStats>();
                if (movement != null)
                    yield return movement.ApproachCombatTarget(EnemyApproachPoint(actor, target, attacker), target.transform, false);
                if (!actor.IsAlive || !target.IsAlive || !stageManager.IsInBattle) yield break;
            }
            if (blockedEnemies.Remove(actor))
            {
                if (movement != null) yield return movement.ReturnFromCombatTarget();
                Debug.Log($"{actor.name} skipped by tactical item.", actor);
                yield break;
            }
        }

        // 1) Timed key press; 2) question from ENEMY knowledge, only if key succeeded.
        bool succeededKey = false;
        bool correctAnswer = false;
        if (reactionPanel != null)
        {
            QuestTutorial.Combat("Defense", "Press the shown key before time runs out. Answer correctly to defend.", defense: true);
            reactionPanel.Begin(defenseReactionSeconds);
            while (!reactionPanel.IsResolved && stageManager.IsInBattle && actor.IsAlive && target.IsAlive)
                yield return null;
            succeededKey = reactionPanel.IsResolved && reactionPanel.Succeeded;
            reactionPanel.Hide();
            QuestTutorial.HideCombat();
        }
        else Debug.LogWarning("BattleReactionPanel is missing: defense fails, full damage applies.", this);

        string defenseTopic = GameManager.Instance?.SelectedNode?.Knowledge ?? attacker.Knowledge;
        if (succeededKey && questionBank != null && questionPanel != null &&
            questionBank.HasQuestions(defenseTopic))
        {
            BattleQuestionBank.Question q = questionBank.DrawForLevel(defenseTopic, CurrentQuestionLevel);
            if (q != null)
            {
                bool answered = false;
                questionPanel.Show(q, correct => { correctAnswer = correct; answered = true; }, defense: true);
                itemController?.BeginQuestion(target);
                while (!answered && stageManager.IsInBattle && actor.IsAlive && target.IsAlive)
                    yield return null;
                questionPanel.CloseWithoutResult();
                itemController?.SetPhase(QuizBattleItemController.Phase.None, null);
                if (!answered) yield break;
            }
        }
        else if (succeededKey)
            Debug.LogWarning($"No defense question available for ENEMY knowledge '{defenseTopic}'. Full damage will apply.", this);

        if (!actor.IsAlive || !target.IsAlive || !stageManager.IsInBattle) yield break;

        var boss = actor.GetComponent<BossCombat>();
        // Play the enemy attack ONLY after the defense question/QTE is resolved.
        actor.Animation?.SetMotion(move != EnemyTactics.Move.Normal || (boss && boss.Special(defender))
            ? BattleCharacterAnimator.Motion.Ability : BattleCharacterAnimator.Motion.Attack);
        bool ranged = IsRangedAttacker(actor);
        var spellCaster = actor.GetComponent<SampledBossSpells>();
        if (spellCaster)
            yield return spellCaster.Cast(target, boss.Attacks, succeededKey && correctAnswer);
        else
        {
            if (!ranged) StartCoroutine(PlaySwing(actor, target, GameSounds.Bank?.Attack));
            yield return new WaitForSeconds(ranged ? fireball.releaseDelay : reactionDuration);
        }
        if (!actor || !target || !actor.IsAlive || !target.IsAlive || !stageManager.IsInBattle) yield break;
        if (ranged && !spellCaster)
        {
            flying.Add(BattleFireball.Launch(actor, target, fireball));
            if (move == EnemyTactics.Move.Explosion)
                foreach (var ally in heroes)
                    if (ally && ally.IsAlive && ally != target)
                        flying.Add(BattleFireball.Launch(actor, ally, fireball));
            yield return FlyUntilImpact(actor, null);
            if (actor == null || !actor.IsAlive || target == null || !target.IsAlive || !stageManager.IsInBattle)
                yield break;
        }

        float incomingItemMultiplier = itemController != null ? itemController.ConsumeIncomingMultiplier() : 1f;
        bool defended = succeededKey && correctAnswer;
        RecordTarget(target);
        int living = 0;
        foreach (var hero in heroes)
            if (hero && hero.IsAlive) living++;
        BossPattern.Hit hit = boss ? boss.Strike(target, defended, living) : default;
        float multiplier = 1f;
        if (tactics != null)
        {
            multiplier *= tactics.Strike(move, defender.HpPercent, living);
            if (move == EnemyTactics.Move.Deception && !defended) DrainMana();
        }
        bool halfArmor = hit.HalfArmor || tactics?.Class == "Sorcerer" || move == EnemyTactics.Move.CrushingBlow;
        multiplier *= ConsumeShadowPenalty(actor);
        int incomingDamage = Mathf.RoundToInt((boss ? hit.Primary : attacker.EffectiveDamage) * incomingItemMultiplier * multiplier);
        if (hit.Others > 0)
            ApplyExplosion(target, Mathf.RoundToInt(hit.Others * incomingItemMultiplier * multiplier), defended,
                false, actor.GetComponent<GravityLordSpells>());
        if (move == EnemyTactics.Move.Explosion) ApplyExplosion(target, incomingDamage, defended);
        int before = defender.Hp;
        string reaction = (defender.DefenseReaction ?? "").Trim();
        if (succeededKey && correctAnswer &&
            string.Equals(reaction, "Dodge", StringComparison.OrdinalIgnoreCase))
        {
            int reducedDamage = Mathf.RoundToInt(incomingDamage * defender.DefenseDamageTakenPercent / 100f);
            target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Dodge);
            ShowDodgeText(target);
            defender.TakeDamage(ApplyShield(target, reducedDamage), true, halfArmor);
            int dealt = before - defender.Hp;
            if (hit.Drain) attacker.Heal(Mathf.CeilToInt((dealt) * .5f));
            manaManager?.RestoreMana(defender.ManaRegenOnCounter);
            if (target.IsAlive && defender.ActiveClass == "Undead") defender.Heal(5);
            Debug.Log($"Successful Dodge defense: {target.name} receives {reducedDamage}/{incomingDamage} damage.", this);
            yield return new WaitForSeconds(reactionDuration);
        }
        else if (succeededKey && correctAnswer &&
            string.Equals(reaction, "CounterAttack", StringComparison.OrdinalIgnoreCase))
        {
            int counterDamage = Mathf.RoundToInt(defender.Damage * defender.CounterDamagePercent / 100f);
            Debug.Log($"Successful CounterAttack: {target.name} takes 0 and counters for {counterDamage}.", this);
            yield return PerformCounterAttack(target, actor, counterDamage);
        }
        else
        {
            target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Hit);
            int applied = ApplyShield(target, incomingDamage);
            defender.TakeDamage(applied, applied < incomingDamage, halfArmor);
            if (hit.Drain) attacker.Heal(Mathf.CeilToInt((before - defender.Hp) * .5f));
            Debug.Log($"Failed defensive reaction: {target.name} takes {applied}/{incomingDamage} damage.", this);
            yield return new WaitForSeconds(reactionDuration);
        }

        if (spellCaster) yield return spellCaster.Recover();
        FinishTauntAttack(target);
        if (target != null && target.IsAlive)
            target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
        if (actor != null && actor.IsAlive && stageManager.IsInBattle && movement != null)
            yield return movement.ReturnFromCombatTarget();
    }

    private static void ShowDodgeText(BattleUnit target)
    {
        if (target == null) return;
        BattleCombatFeedback feedback = target.GetComponent<BattleCombatFeedback>();
        if (feedback == null) feedback = target.gameObject.AddComponent<BattleCombatFeedback>();
        feedback.ShowDodge();
    }

    private static void ShowCounterAttackText(BattleUnit damageReceiver)
    {
        if (damageReceiver == null) return;
        BattleCombatFeedback feedback = damageReceiver.GetComponent<BattleCombatFeedback>();
        if (feedback == null) feedback = damageReceiver.gameObject.AddComponent<BattleCombatFeedback>();
        feedback.ShowCounterAttack();
    }

    // Enemy classes are configured in the Inspector to avoid relying on AI Role tags.
    private bool IsRangedAttacker(BattleUnit unit)
    {
        if (unit == null) return false;
        BattleCombatStats stats = unit.GetComponent<BattleCombatStats>();
        if (stats == null) return false;
        if (unit.Team == BattleUnit.Side.Hero) return IsRangedHero(stats, unit);
        if (unit.TryGetComponent<BossCombat>(out var boss)) return boss.Ranged;
        if (rangedEnemyClasses == null) return false;
        string name = stats.ClassName;
        foreach (string rangedClass in rangedEnemyClasses)
            if (!string.IsNullOrWhiteSpace(rangedClass) &&
                string.Equals(name, rangedClass.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    // Counterattacks resolve where the original attacker CURRENTLY stands, not at
    // their spawn point. For a Mage, this is the Ranged Hero Attack Point.
    // The label appears before the approach; damage appears on impact via TakeDamage.
    private IEnumerator PerformCounterAttack(BattleUnit counterUnit, BattleUnit receiver, int damage)
    {
        while (counterUnit && stageManager.IsInBattle &&
               counterUnit.TryGetComponent<MutationKingSpells>(out var king) && king.Transforming)
            yield return null;
        if (counterUnit == null || receiver == null || !counterUnit.IsAlive ||
            !receiver.IsAlive || !stageManager.IsInBattle) yield break;

        // The original strike is over. Never replay it between consecutive counters.
        receiver.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);

        ShowCounterAttackText(counterUnit);
        BattleCharacterMovement counterMovement = counterUnit.GetComponent<BattleCharacterMovement>();
        BattleCombatStats stats = counterUnit.GetComponent<BattleCombatStats>();
        bool moved = false;

        // The attacker may already occupy the casting point. Fire a ranged counter in place.
        // Painter always counters with a brush slash, even before a ranged turn.
        bool rangedCounter = counterUnit.Team == BattleUnit.Side.Enemy && IsRangedAttacker(counterUnit)
            && !counterUnit.TryGetComponent<MadPainterSpells>(out _);
        if (!rangedCounter && counterMovement != null && stats != null)
        {
            float reach = counterUnit.Team == BattleUnit.Side.Enemy
                ? GetEnemyClassAttackDistance(stats)
                : GetMeleeDistance(stats, counterUnit);
            reach = Mathf.Max(0.1f, reach);

            // Use the receiver's current world position (including any ranged attack point).
            Vector3 offset = counterUnit.transform.position - receiver.transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.0001f)
            {
                offset = -receiver.transform.forward;
                offset.y = 0f;
            }
            if (offset.sqrMagnitude < 0.0001f) offset = Vector3.right;

            if (counterUnit.TryGetComponent<ImmortalEmperorSpells>(out var emperor))
                reach = emperor.ApproachDistance(receiver, offset, true);
            else if (counterUnit.TryGetComponent<SampledBossSpells>(out var sampled))
                reach=sampled.MeleeDistance(receiver,offset,true,reach);
            Vector3 destination = receiver.transform.position + offset.normalized * reach;
            float currentDistance = Vector2.Distance(
                new Vector2(counterUnit.transform.position.x, counterUnit.transform.position.z),
                new Vector2(destination.x, destination.z));
            // Avoid unnecessary travel when already at the required attack location.
            if (currentDistance > 0.15f)
            {
                moved = true;
                yield return counterMovement.ApproachCombatTarget(destination, receiver.transform, false);
            }
        }

        if (counterUnit != null && counterUnit.IsAlive && receiver != null && receiver.IsAlive &&
            stageManager.IsInBattle)
        {
            counterUnit.Animation?.SetMotion(BattleCharacterAnimator.Motion.CounterAttack);
            var counterCaster = counterUnit.GetComponent<SampledBossSpells>();
            if (counterCaster)
                yield return counterCaster.Cast(receiver, 0, false, counter: true);
            else
            {
                if (!rangedCounter) StartCoroutine(PlaySwing(counterUnit, receiver, GameSounds.Bank?.Counter));
                yield return new WaitForSeconds(rangedCounter ? fireball.releaseDelay : reactionDuration);
                if (rangedCounter && counterUnit && counterUnit.IsAlive && receiver && receiver.IsAlive && stageManager.IsInBattle)
                {
                    flying.Add(BattleFireball.Launch(counterUnit, receiver, fireball));
                    yield return FlyUntilImpact(counterUnit, null, true);
                }
            }
            if (counterUnit != null && counterUnit.IsAlive && receiver != null && receiver.IsAlive &&
                stageManager.IsInBattle && damage > 0)
            {
                BattleCombatStats receiverStats = receiver.GetComponent<BattleCombatStats>();
                int appliedDamage = ApplyShield(receiver, damage);
                if (counterUnit.Team == BattleUnit.Side.Hero && stats != null)
                    manaManager?.RestoreMana(stats.ManaRegenOnCounter);
                receiverStats?.TakeDamage(appliedDamage, appliedDamage < damage, source: counterUnit);
                if (receiver.IsAlive && stageManager.IsInBattle)
                {
                    receiver.Animation?.SetMotion(BattleCharacterAnimator.Motion.Hit);
                    yield return new WaitForSeconds(reactionDuration);
                    if (receiver != null && receiver.IsAlive && stageManager.IsInBattle)
                        receiver.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
                }
            }
            if (counterCaster) yield return counterCaster.Recover();
        }

        if (counterUnit != null && counterUnit.IsAlive && moved && counterMovement != null &&
            stageManager.IsInBattle)
            yield return counterMovement.ReturnFromCombatTarget();
        else if (counterUnit != null && counterUnit.IsAlive)
            counterUnit.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
    }

    private BattleUnit previousTarget;
    private int repeatCount;
    private readonly Dictionary<BattleUnit,float> actionThreat = new();

    private void RecordTarget(BattleUnit target)
    {
        repeatCount = previousTarget == target ? repeatCount + 1 : 1;
        previousTarget = target;
    }

    private float Threat(EnemyTactics tactics, BattleUnit hero)
    {
        var stats = hero.GetComponent<BattleCombatStats>();
        float weight = EnemyTactics.Weight(tactics.Class, stats.ActiveClass, stats.HpPercent,
            previousTarget == hero ? repeatCount : 0, tactics.LastAttacker == hero);
        if (shields.ContainsKey(hero)) weight *= .8f;
        if (armedRevive.Contains(hero)) weight *= .9f;
        if (actionThreat.TryGetValue(hero, out float activity)) weight *= activity;
        return weight;
    }

    private BattleUnit PickByThreat(EnemyTactics tactics, List<BattleUnit> alive)
    {
        // Ambush breaks ties by threat. Taunt is resolved before this method.
        if (tactics.Next(enemies) == EnemyTactics.Move.Ambush)
        {
            float lowest = 100f;
            foreach (var hero in alive) lowest = Mathf.Min(lowest, hero.GetComponent<BattleCombatStats>().HpPercent);
            alive.RemoveAll(h => h.GetComponent<BattleCombatStats>().HpPercent > lowest);
        }
        float total = 0;
        foreach (var hero in alive) total += Threat(tactics, hero);
        float roll = UnityEngine.Random.value * total;
        foreach (var hero in alive)
            if ((roll -= Threat(tactics, hero)) < 0) return hero;
        return alive[alive.Count - 1];
    }

    private static int CounterPower(BattleCombatStats enemy, BattleCombatStats hero)
    {
        int power = enemy.Tactics != null || enemy.ClassName == "Boss" ? enemy.Damage : hero.EffectiveDamage;
        return Mathf.RoundToInt(power * enemy.CounterDamagePercent / 100f);
    }

    private void ApplyExplosion(BattleUnit primary, int damage, bool defended, bool halfArmor = true, GravityLordSpells gravity = null)
    {
        // The primary target resolves the only counter and mana reaction.
        foreach (var ally in heroes.ToArray())
        {
            if (!ally || !ally.IsAlive || ally == primary) continue;
            var stats = ally.GetComponent<BattleCombatStats>();
            int taken = defended ? Mathf.RoundToInt(damage * stats.DefenseDamageTakenPercent / 100f) : damage;
            int applied = ApplyShield(ally, taken);
            if (gravity) gravity.Ripple(ally);
            stats.TakeDamage(applied, applied < damage, halfArmor);
            if (defended && ally.IsAlive && stats.ActiveClass == "Undead") stats.Heal(5);
        }
    }

    private void DrainMana()
    {
        if (manaManager) manaManager.SpendMana(Mathf.Min(10, manaManager.CurrentMana));
    }

    private BattleUnit ChooseEnemyTarget(BattleUnit enemy)
    {
        var alive = new List<BattleUnit>();
        foreach (BattleUnit hero in heroes)
            if (hero != null && hero.IsAlive && hero.GetComponent<BattleCombatStats>() != null)
                alive.Add(hero);
        if (alive.Count == 0) return null;

        if (enemy.TryGetComponent<BossCombat>(out var boss))
            return boss.PickTarget(alive);
        BattleCombatStats ai = enemy.GetComponent<BattleCombatStats>();
        if (ai == null) return PickWeightedHero(alive);
        if (ai.Tactics != null) return PickByThreat(ai.Tactics, alive);

        var preferred = new List<BattleUnit>();
        string[] classes = ai.PreferredTargetClasses.Split(',');
        foreach (BattleUnit hero in alive)
        {
            string className = hero.GetComponent<BattleCombatStats>().ActiveClass;
            foreach (string value in classes)
                if (!string.IsNullOrWhiteSpace(value) &&
                    string.Equals(value.Trim(), className, StringComparison.OrdinalIgnoreCase))
                {
                    preferred.Add(hero);
                    break;
                }
        }
        if (preferred.Count > 0 && UnityEngine.Random.Range(0, 100) < ai.PreferredClassChancePercent)
            return PickWeightedHero(preferred);

        BattleUnit weakest = alive[0];
        foreach (BattleUnit hero in alive)
            if (hero.GetComponent<BattleCombatStats>().HpPercent <
                weakest.GetComponent<BattleCombatStats>().HpPercent)
                weakest = hero;
        if (weakest.GetComponent<BattleCombatStats>().HpPercent < ai.LowHpThresholdPercent &&
            UnityEngine.Random.Range(0, 100) < ai.LowHpTargetChancePercent)
            return weakest;

        return PickWeightedHero(alive);
    }

    private void CancelFireballs()
    {
        foreach (var ball in flying)
            if (ball != null) Destroy(ball.gameObject);
        flying.Clear();
    }

    const float SwingLead = .14f;

    // Keep the existing damage timer independent of the audio lead.
    private IEnumerator PlaySwing(BattleUnit actor, BattleUnit target, SoundBank.Sound sound)
    {
        if (reactionDuration > SwingLead)
            yield return new WaitForSeconds(reactionDuration - SwingLead);
        if (actor && actor.IsAlive && target && target.IsAlive && stageManager && stageManager.IsInBattle)
            GameSounds.Play(sound);
    }

    private IEnumerator FlyUntilImpact(BattleUnit actor, Action<BattleUnit> onHit, bool counter = false)
    {
        bool played = false;
        while (flying.Count > 0)
        {
            yield return null;
            if (actor == null || !actor.IsAlive || !stageManager.IsInBattle)
            {
                CancelFireballs();
                yield break;
            }
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var ball = flying[i];
                if (ball == null || ball.Target == null || !ball.Target.IsAlive)
                {
                    if (ball != null) Destroy(ball.gameObject);
                    flying.RemoveAt(i);
                    continue;
                }
                if (!played && ball.SecondsToImpact <= SwingLead + Time.deltaTime)
                {
                    GameSounds.Play(counter ? GameSounds.Bank?.Counter : GameSounds.Bank?.Attack);
                    played = true;
                }
                if (!ball.Advance(Time.deltaTime)) continue;
                flying.RemoveAt(i);
                onHit?.Invoke(ball.Target);
                // A lethal impact can end the stage and clear the whole volley.
                if (flying.Count == 0) yield break;
            }
        }
    }

    private IEnumerator AnimateAndStrike(BattleUnit actor, List<BattleUnit> targets, int bonusDamagePercent = 0, float itemMultiplier = 1f)
    {
        BattleCharacterMovement movement = actor.GetComponent<BattleCharacterMovement>();
        BattleCombatStats attacker = actor.GetComponent<BattleCombatStats>();
        if (attacker == null) yield break;
        BattleUnit firstTarget = null;
        foreach (BattleUnit candidate in targets)
            if (candidate != null && candidate.IsAlive) { firstTarget = candidate; break; }
        if (firstTarget == null) yield break;

        if (movement != null)
        {
            if (IsRangedHero(attacker, actor))
            {
                // Ranged attacks use one shared central point, even when Mage targets 2-3 enemies.
                Transform point = rangedHeroAttackPoint != null
                    ? rangedHeroAttackPoint : ResolveDestination(actor);
                if (point != null)
                    yield return movement.ApproachCombatTarget(point.position, firstTarget.transform);
                else
                    Debug.LogWarning("BattleTurnManager: Ranged Hero Attack Point is not assigned. Ranged hero attacks from current position.", this);
            }
            else
            {
                // The exact selected enemy's spawn Transform, not the current enemy count/slot.
                Transform enemySpawn = enemySpawner != null
                    ? enemySpawner.GetSpawnPointForEnemy(firstTarget.gameObject) : null;
                Vector3 enemyPosition = enemySpawn != null
                    ? enemySpawn.position : firstTarget.transform.position;
                Vector3 approach = actor.transform.position - enemyPosition;
                approach.y = 0f;
                if (approach.sqrMagnitude < 0.0001f)
                {
                    approach = -firstTarget.transform.forward;
                    approach.y = 0f;
                }
                if (approach.sqrMagnitude < 0.0001f) approach = Vector3.left;
                Vector3 destination = enemyPosition + approach.normalized * GetMeleeDistance(attacker, actor);
                yield return movement.ApproachCombatTarget(destination, firstTarget.transform);
            }
        }
        if (!actor.IsAlive || !stageManager.IsInBattle) yield break;
        actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Attack);
        bool ranged = IsRangedHero(attacker, actor);
        if (!ranged) StartCoroutine(PlaySwing(actor, firstTarget, GameSounds.Bank?.Attack));
        yield return new WaitForSeconds(ranged ? fireball.releaseDelay : reactionDuration);
        if (actor == null || !actor.IsAlive || !stageManager.IsInBattle) yield break;
        int baseDamage = NormalPower(attacker, targets.Count);
        int damage = Mathf.RoundToInt(baseDamage * (1f + bonusDamagePercent / 100f) * itemMultiplier);
        if (targets.Count > 1) actionThreat[actor] = 1.2f;
        if (attacker.ActiveClass == "Healer") BlessWeakest();
        if (ranged)
        {
            var counterTargets = new List<BattleUnit>();


            foreach (BattleUnit target in targets)
                if (target != null && target.IsAlive)
                    flying.Add(BattleFireball.Launch(actor, target, fireball));

            yield return FlyUntilImpact(actor, target =>
            {
                BattleCombatStats defender = target.GetComponent<BattleCombatStats>();
                if (defender == null) return;

                ApplyPoison(attacker, target);
                bool dodge = UnityEngine.Random.Range(0, 100) < defender.EffectiveDodgePercent;
                target.Animation?.SetMotion(dodge
                    ? BattleCharacterAnimator.Motion.Dodge
                    : BattleCharacterAnimator.Motion.Hit);
                if (dodge) ShowDodgeText(target);

                if (dodge)
                {
                    // A Dodge mitigates incoming damage instead of negating it.
                    // ShowDodgeText appears above the actual damage popup from TakeDamage.
                    int reducedDamage = Mathf.RoundToInt(damage * defender.DodgeDamagePercent(enemyDodgeDamageTakenPercent) / 100f);
                    defender.TakeDamage(reducedDamage, true, source: actor);
                }
                else
                {
                    defender.TakeDamage(damage, source: actor);
                    if (target != null && target.IsAlive &&
                        UnityEngine.Random.Range(0, 100) < defender.EffectiveCounterPercent)
                        counterTargets.Add(target);
                }
            });

            if (!stageManager.IsInBattle) yield break;
            if (actor != null && actor.IsAlive)
                actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
            yield return new WaitForSeconds(reactionDuration);

            foreach (BattleUnit target in targets)
                if (target != null && target.IsAlive)
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);

            // Wait for the full volley before a counter unit approaches the caster.
            if (actor.IsAlive && stageManager.IsInBattle && counterTargets.Count > 0)
            {
                foreach (BattleUnit counterUnit in counterTargets)
                {
                    if (counterUnit == null || !counterUnit.IsAlive || !actor.IsAlive ||
                        !stageManager.IsInBattle) break;
                    BattleCombatStats defender = counterUnit.GetComponent<BattleCombatStats>();
                    if (defender == null) continue;
                    int counterDamage = CounterPower(defender, attacker);
                    yield return PerformCounterAttack(counterUnit, actor, counterDamage);
                }
            }
        }
        else
        {
            foreach (BattleUnit target in targets)
            {
                if (target == null || !target.IsAlive) continue;
                BattleCombatStats defender = target.GetComponent<BattleCombatStats>();
                if (defender == null) continue;
                ApplyPoison(attacker, target);
                bool dodge = UnityEngine.Random.Range(0, 100) < defender.EffectiveDodgePercent;
                if (dodge)
                {
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Dodge);
                    ShowDodgeText(target);
                    int reducedDamage = Mathf.RoundToInt(damage * defender.DodgeDamagePercent(enemyDodgeDamageTakenPercent) / 100f);
                    defender.TakeDamage(reducedDamage, true, source: actor);
                    yield return new WaitForSeconds(reactionDuration);
                }
                else
                {
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Hit);
                    defender.TakeDamage(damage, source: actor);
                    yield return new WaitForSeconds(reactionDuration);
                }
                if (target != null && target.IsAlive)
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
                if (!dodge && target != null && target.IsAlive && actor.IsAlive &&
                    UnityEngine.Random.Range(0, 100) < defender.EffectiveCounterPercent)
                {
                    int counterDamage = CounterPower(defender, attacker);
                    yield return PerformCounterAttack(target, actor, counterDamage);
                }
                if (!actor.IsAlive || !stageManager.IsInBattle) break;
            }
        }
        if (actor.IsAlive && stageManager.IsInBattle && movement != null)
            yield return movement.ReturnFromCombatTarget();
    }

    // Use the same class displayed by the enemy tooltip.
    private float GetEnemyClassAttackDistance(BattleCombatStats stats)
    {
        string role = stats != null ? stats.ClassName : null;
        if (string.IsNullOrWhiteSpace(role)) return defaultEnemyClassAttackDistance;

        switch (role.Trim().ToLowerInvariant())
        {
            case "brute": return bruteAttackDistance;
            case "berserker": return berserkerAttackDistance;
            case "bandit": return banditAttackDistance;
            case "trickster": return tricksterAttackDistance;
            case "sorcerer": return sorcererAttackDistance;
            case "shaman": return shamanAttackDistance;
            default: return defaultEnemyClassAttackDistance;
        }
    }

    // Distances are configured by hero CLASS, not by spawn slot or specific enemy.
    // The target position still comes from the chosen enemy's spawn point.
    private float GetMeleeDistance(BattleCombatStats stats, BattleUnit actor)
    {
        string className = stats != null ? stats.ActiveClass : null;
        if (string.IsNullOrWhiteSpace(className)) return heroMeleeDistance;

        switch (className.Trim().ToLowerInvariant())
        {
            case "hero": return heroMeleeDistance;
            case "tank": return tankMeleeDistance;
            case "assassin": return assassinMeleeDistance;
            case "mage": return mageMeleeDistance;
            case "healer": return healerMeleeDistance;
            case "undead": return undeadMeleeDistance;
            case "druid": return druidMeleeDistance;
            default: return heroMeleeDistance;
        }
    }

    private bool IsRangedHero(BattleCombatStats stats, BattleUnit actor)
    {
        if (stats == null || rangedHeroClasses == null) return false;
        foreach (string className in rangedHeroClasses)
            if (!string.IsNullOrWhiteSpace(className) &&
                string.Equals(className.Trim(), stats.ActiveClass, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private Transform ResolveDestination(BattleUnit unit)
    {
        Transform[] array = unit.Team == BattleUnit.Side.Hero ? heroAttackPoints : enemyAttackPoints;
        if (array != null && unit.Slot >= 0 && unit.Slot < array.Length && array[unit.Slot] != null)
            return array[unit.Slot];
        return unit.Team == BattleUnit.Side.Hero ? defaultHeroAttackPoint : defaultEnemyAttackPoint;
    }

    // The extra-turn item overrides individual same-side cycling, but never
    // creates a streak of three hero turns. It is not a permanent turn bonus.
    private void InsertExtraHeroTurn(BattleUnit hero)
    {
        if (hero == null || !hero.IsAlive) return;
        List<BattleUnit> remainder = new List<BattleUnit>(upcomingTurns);
        int insertAt = 0;
        if (playedLastSide == BattleUnit.Side.Hero && playedStreak >= 2)
        {
            // An enemy must act before the bonus hero action.
            insertAt = remainder.FindIndex(u => u != null && u.IsAlive && u.Team == BattleUnit.Side.Enemy);
            if (insertAt < 0) insertAt = remainder.Count;
            else insertAt++;
        }
        remainder.Insert(insertAt, hero);
        upcomingTurns.Clear();
        foreach (BattleUnit turn in remainder) upcomingTurns.Enqueue(turn);
    }

    public void BlockEnemyWithItem(BattleUnit enemy)
    {
        if (enemy != null && enemy.IsAlive && enemies.Contains(enemy)) blockedEnemies.Add(enemy);
    }

    private void RecordPlayed(BattleUnit unit)
    {
        if (playedLastSide.HasValue && playedLastSide.Value == unit.Team) playedStreak++;
        else { playedLastSide = unit.Team; playedStreak = 1; }

        List<BattleUnit> team = unit.Team == BattleUnit.Side.Hero ? heroes : enemies;
        HashSet<BattleUnit> used = unit.Team == BattleUnit.Side.Hero ? heroPlayedInCycle : enemyPlayedInCycle;
        used.Add(unit);
        int alive = 0;
        foreach (BattleUnit member in team) if (member != null && member.IsAlive) alive++;
        if (used.Count >= alive) used.Clear();
    }

    private void OnUnitDied(BattleUnit unit)
    {
        if (unit.Team == BattleUnit.Side.Hero && armedRevive.Remove(unit))
        {
            BattleCombatStats stats = unit.GetComponent<BattleCombatStats>();
            int percent = revivePercent.TryGetValue(unit, out int saved) ? saved : 40;
            revivePercent.Remove(unit);
            if (stats != null && stats.Revive(percent))
            {
                revived.Add(unit);
                Debug.Log($"Death Pact: {unit.name} resurrected at {stats.Hp}/{stats.MaxHp} HP.", unit);
                // No turn queue removal: unit was revived during the same death event.
                return;
            }
        }
        shields.Remove(unit);
        nextActionDamageBuff.Remove(unit);
        RestoreDruid(unit);
        poisonTurns.Remove(unit);
        weakenedBosses.Remove(unit);
        armedRevive.Remove(unit); revivePercent.Remove(unit);
        if (tauntingTank == unit) EndTaunt();
        if (unit.Team == BattleUnit.Side.Enemy && enemySpawner != null)
            enemySpawner.ReportEnemyDefeated(unit.gameObject);

        // Remove all pre-scheduled turns of dead actors and regenerate from the
        // ACTUALLY played team cycles; preserve the max-two-team streak rule.
        heroPlayedInCycle.Remove(unit);
        enemyPlayedInCycle.Remove(unit);
        blockedEnemies.Remove(unit);
        upcomingTurns.Clear();
        ResetScheduleFromPlayed();
        FillUpcoming(Mathf.Max(1, previewTurnCount));
        if (turnOrder != null) turnOrder.Show(currentActor, upcomingTurns);

        // The shared max mana depends on having three LIVING heroes with the same
        // Knowledge. Recalculate immediately after a hero dies; keep remaining
        // mana (clamped to the new cap), never refill between stages.
        if (unit.Team == BattleUnit.Side.Hero)
            manaManager?.InitializeForParty(heroes);
    }

    private void ResetScheduleFromPlayed()
    {
        heroBag = new TeamBag(heroes, heroPlayedInCycle);
        enemyBag = new TeamBag(enemies, enemyPlayedInCycle);
        scheduledLastSide = playedLastSide;
        scheduledStreak = playedStreak;
    }

    private void FillUpcoming(int targetCount)
    {
        if (heroBag == null || enemyBag == null) ResetScheduleFromPlayed();
        while (upcomingTurns.Count < targetCount && HasAlive(heroes) && HasAlive(enemies))
        {
            bool canHero = heroBag.HasAlive();
            bool canEnemy = enemyBag.HasAlive();
            if (!canHero || !canEnemy) break;

            BattleUnit.Side side;
            if (scheduledStreak >= 2 && scheduledLastSide.HasValue)
                side = scheduledLastSide.Value == BattleUnit.Side.Hero
                    ? BattleUnit.Side.Enemy : BattleUnit.Side.Hero;
            else side = UnityEngine.Random.value < 0.5f ? BattleUnit.Side.Hero : BattleUnit.Side.Enemy;

            BattleUnit next = side == BattleUnit.Side.Hero ? heroBag.Draw() : enemyBag.Draw();
            if (next == null) break;
            upcomingTurns.Enqueue(next);
            if (scheduledLastSide.HasValue && scheduledLastSide.Value == side) scheduledStreak++;
            else { scheduledLastSide = side; scheduledStreak = 1; }
        }
    }

    private static bool HasAlive(List<BattleUnit> team)
    {
        foreach (BattleUnit unit in team) if (unit != null && unit.IsAlive) return true;
        return false;
    }

    private void ClearTurnOrder()
    {
        currentActor = null;
        if (turnOrder != null) turnOrder.Hide();
    }

    private void StopStageTurns(int stageId)
    {
        CancelFireballs();
        ClearTurnOrder();
        itemController?.Hide();
        if (running != null) { StopCoroutine(running); running = null; }
        actionPanel?.Hide();
        targetSelector?.Close();
        enemyOutlineHighlighter?.ClearAll();
        questionPanel?.CloseWithoutResult();
        reactionPanel?.Hide();
        foreach (BattleUnit unit in heroes) CleanUnit(unit);
        foreach (BattleUnit unit in enemies) CleanUnit(unit);
        wildStrikeUsed.Clear(); shapeshiftReady.Clear();
        blockedEnemies.Clear();
        actionThreat.Clear(); previousTarget = null; repeatCount = 0;
        shields.Clear(); nextActionDamageBuff.Clear();
        // StopStageTurns runs at the END of each stage, before heroes walk again.
        // Restore the Druid model and animation for walking and next stage.
        EndTaunt();
        foreach (var hero in heroes) RestoreDruid(hero);
        poisonTurns.Clear();
        weakenedBosses.Clear();
        // Pacts, their shared cost and the once-per-hero limit last the entire level.
        heroes.Clear(); enemies.Clear(); upcomingTurns.Clear(); playedTurns.Clear();
        heroPlayedInCycle.Clear(); enemyPlayedInCycle.Clear();
        heroBag = null; enemyBag = null;
        playedLastSide = null; scheduledLastSide = null;
        playedStreak = scheduledStreak = turnsSinceRefill = 0;
    }

    private void CleanUnit(BattleUnit unit)
    {
        if (unit == null) return;
        unit.OnDied -= OnUnitDied;
        var movement = unit.GetComponent<BattleCharacterMovement>();
        if (movement != null) movement.RestoreHome();
    }

    private sealed class TeamBag
    {
        private readonly List<BattleUnit> members;
        private readonly List<BattleUnit> pending = new List<BattleUnit>();
        private readonly HashSet<BattleUnit> alreadyPlayed;

        public TeamBag(List<BattleUnit> all, HashSet<BattleUnit> used)
        {
            members = all;
            alreadyPlayed = new HashSet<BattleUnit>(used);
            Refill();
        }

        public bool HasAlive()
        {
            foreach (BattleUnit u in members) if (u != null && u.IsAlive) return true;
            return false;
        }

        private void Refill()
        {
            pending.Clear();
            foreach (BattleUnit u in members)
                if (u != null && u.IsAlive && !alreadyPlayed.Contains(u)) pending.Add(u);
            if (pending.Count == 0)
            {
                alreadyPlayed.Clear();
                foreach (BattleUnit u in members) if (u != null && u.IsAlive) pending.Add(u);
            }
            for (int i = pending.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                BattleUnit temp = pending[i]; pending[i] = pending[j]; pending[j] = temp;
            }
        }

        public BattleUnit Draw()
        {
            pending.RemoveAll(u => u == null || !u.IsAlive);
            if (pending.Count == 0) Refill();
            if (pending.Count == 0) return null;
            BattleUnit u = pending[pending.Count - 1];
            pending.RemoveAt(pending.Count - 1);
            alreadyPlayed.Add(u);
            if (pending.Count == 0) alreadyPlayed.Clear();
            return u;
        }
    }
}
