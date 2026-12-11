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
    [SerializeField] private BattleReactionPanel reactionPanel;
    [SerializeField, Min(0.1f)] private float defenseReactionSeconds = 2.5f;
    [SerializeField, Range(1, 5)] private int questionDifficulty = 1;
    [SerializeField, Min(0.1f)] private float reactionDuration = 0.45f;

    [Header("Turn Queue")]
    [SerializeField, Min(1)] private int previewTurnCount = 15;
    [SerializeField, Min(1)] private int refillAfterPlayed = 6;
    [SerializeField] private bool logTurns = true;

    // An affected enemy skips its next turn once, then is cleared.
    // The Druid copies the selected teammate directly; no separate model references required.

    private readonly HashSet<BattleUnit> blockedEnemies = new HashSet<BattleUnit>();
    // Runtime ability effects; never rewrite base XML combat stats.
    private readonly Dictionary<BattleUnit, int> shieldEnemyTurns = new Dictionary<BattleUnit, int>();
    private readonly Dictionary<BattleUnit, int> shieldPercent = new Dictionary<BattleUnit, int>();
    private readonly Dictionary<BattleUnit, int> nextActionDamageBuff = new Dictionary<BattleUnit, int>();
    private readonly Dictionary<BattleUnit, string> druidForm = new Dictionary<BattleUnit, string>();
    private readonly HashSet<BattleUnit> armedRevive = new HashSet<BattleUnit>();
    private readonly Dictionary<BattleUnit, int> revivePercent = new Dictionary<BattleUnit, int>();
    private readonly Dictionary<BattleUnit, int> reviveActivations = new Dictionary<BattleUnit, int>();
    private BattleUnit tauntingTank;
    private int tauntEnemyTurns;
    private readonly List<BattleUnit> heroes = new List<BattleUnit>();
    private readonly List<BattleUnit> enemies = new List<BattleUnit>();
    private readonly Queue<BattleUnit> upcomingTurns = new Queue<BattleUnit>();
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

    private void Update()
    {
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
            if (anim.Current != state) anim.SetMotion(state);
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

    private void AddUnit(GameObject actor, BattleUnit.Side side, int slot, List<BattleUnit> team)
    {
        BattleUnit unit = actor.GetComponent<BattleUnit>();
        if (unit == null) unit = actor.AddComponent<BattleUnit>();
        unit.Initialize(side, slot);
        unit.OnDied -= OnUnitDied;
        unit.OnDied += OnUnitDied;
        var move = actor.GetComponent<BattleCharacterMovement>();
        if (move == null) move = actor.AddComponent<BattleCharacterMovement>();
        move.CaptureHome();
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
            if (!HasAlive(heroes) || !HasAlive(enemies))
            {
                if (!HasAlive(heroes))
                {
                    foreach (BattleUnit enemy in enemies)
                        if (enemy != null && enemy.IsAlive)
                            enemy.Animation?.SetMotion(BattleCharacterAnimator.Motion.Victory);
                    Debug.LogWarning("Heroes defeated. Game Over UI is not implemented yet.", this);
                }
                break;
            }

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
            if (logTurns) Debug.Log($"Turn {playedTurns.Count + 1}: {actor.Team} [{actor.Slot + 1}] {actor.name}", this);

            if (actor.Team == BattleUnit.Side.Hero)
                yield return HeroTurn(actor);
            else
            {
                if (blockedEnemies.Remove(actor))
                {
                    Debug.Log($"{actor.name} skips its attack (Assassin Block Attack).", actor);
                    // A blocked turn is still an enemy turn for duration-based effects.
                    AdvanceEnemyTurnEffects();
                }
                else
                {
                    yield return EnemyTurn(actor);
                    AdvanceEnemyTurnEffects();
                }
            }

            if (!stageManager.IsInBattle) break;
            if (actor == null || !actor.IsAlive) continue;
            playedTurns.Add(actor);
            RecordPlayed(actor);
            turnsSinceRefill++;
            if (turnsSinceRefill >= Mathf.Max(1, refillAfterPlayed))
            {
                turnsSinceRefill = 0;
                FillUpcoming(Mathf.Max(1, previewTurnCount));
            }
        }
        running = null;
    }

    private IEnumerator HeroTurn(BattleUnit actor)
    {
        if (actionPanel == null || targetSelector == null || questionBank == null || questionPanel == null)
        {
            Debug.LogError("Combat V2 UI dependencies are missing", this);
            yield break;
        }
        BattleCombatStats attacker = actor.GetComponent<BattleCombatStats>();
        if (attacker == null) { Debug.LogError("Hero XML stats not found", actor); yield break; }
        // Missing subject banks cannot be replaced with English questions.
        if (!questionBank.HasQuestions(attacker.Knowledge))
        {
            Debug.LogWarning($"No questions for {attacker.Knowledge}. This hero's attack is unavailable until the correct XML bank is supplied.", actor);
            yield break;
        }

        enemyOutlineHighlighter?.SetHoverEnabled(true);
        string effectiveClass = EffectiveHeroClass(actor, attacker);
        BattleAbilityCatalog.Ability special = abilityCatalog != null ? abilityCatalog.GetForClass(effectiveClass) : null;
        int manaCost = special != null ? AbilityCost(actor, special) : 0;
        bool canAbility = special != null && IsSupportedAbility(special) && manaManager != null &&
                          manaManager.CanSpendMana(manaCost) && IsAbilityUsable(actor, special);
        bool chosen = false, attack = false, useAbility = false;
        actionPanel.Show(actor.name,
            () => { chosen = true; attack = true; },
            () => { chosen = true; useAbility = true; },
            () => { chosen = true; }, canAbility);
        while (!chosen && stageManager.IsInBattle && actor.IsAlive) yield return null;
        actionPanel.Hide();
        if (!actor.IsAlive || !stageManager.IsInBattle) yield break;
        int turnBuff = 0;
        if (nextActionDamageBuff.TryGetValue(actor, out turnBuff))
        {
            nextActionDamageBuff.Remove(actor); // Applies to the beneficiary's next action only.
            if (logTurns) Debug.Log($"{actor.name}: +{turnBuff}% damage buff consumed on this action.", actor);
        }
        if (useAbility)
        {
            if (canAbility) yield return ExecuteSpecialAbility(actor, attacker, special, manaCost);
            yield break;
        }
        if (!attack) yield break;

        var targets = new List<BattleUnit>();
        foreach (BattleUnit e in enemies) if (e != null && e.IsAlive) targets.Add(e);
        if (targets.Count == 0) yield break;
        bool targetFinished = false;
        List<BattleUnit> selected = null;
        // Mage normal multi-target attack (up to three) follows the Abilities XML definition.
        int maxTargets = string.Equals(effectiveClass, "Mage", StringComparison.OrdinalIgnoreCase) ? 3 : 1;
        // The highlight updates with EVERY target click, including Mage multi-target selection.
        Action<List<BattleUnit>> onTargetsChanged =
            current => enemyOutlineHighlighter?.SetSelectedTargets(current);
        targetSelector.OnSelectionChanged += onTargetsChanged;
        enemyOutlineHighlighter?.SetHoverEnabled(true);
        targetSelector.Begin(targets, maxTargets, result => { selected = result; targetFinished = true; });
        while (!targetFinished && stageManager.IsInBattle && actor.IsAlive) yield return null;
        targetSelector.OnSelectionChanged -= onTargetsChanged;
        targetSelector.Close();
        if (selected != null) enemyOutlineHighlighter?.SetSelectedTargets(selected);
        else enemyOutlineHighlighter?.ClearSelectedTargets();
        if (selected == null || selected.Count == 0 || !actor.IsAlive || !stageManager.IsInBattle) yield break;

        BattleQuestionBank.Question q = questionBank.Draw(attacker.Knowledge, questionDifficulty);
        if (q == null) { enemyOutlineHighlighter?.ClearSelectedTargets(); yield break; }
        bool answered = false, correct = false;
        questionPanel.Show(q, value => { correct = value; answered = true; });
        while (!answered && stageManager.IsInBattle && actor.IsAlive) yield return null;
        questionPanel.CloseWithoutResult();
        // Answer submitted: clear persistent target selection, but keep mouse hover
        // active during the attack so outline and HP tooltip appear only on hover.
        enemyOutlineHighlighter?.ClearSelectedTargets();
        enemyOutlineHighlighter?.SetHoverEnabled(true);
        if (!correct || !actor.IsAlive || !stageManager.IsInBattle)
        {
            Debug.Log($"Question {q.Id}: incorrect, hero turn ends without attack", this);
            yield break;
        }
        yield return AnimateAndStrike(actor, selected, turnBuff + ClassSynergyBonus(actor));
        enemyOutlineHighlighter?.SetHoverEnabled(true);
    }

    // Class synergy: three living party heroes of the same effective class gain +20% damage.
    // Druid counts as its copied class only while transformed.
    private int ClassSynergyBonus(BattleUnit actor)
    {
        if (heroes.Count != 3 || actor == null) return 0;
        string sameClass = null;
        foreach (BattleUnit hero in heroes)
        {
            if (hero == null || !hero.IsAlive) return 0;
            BattleCombatStats stats = hero.GetComponent<BattleCombatStats>();
            if (stats == null) return 0;
            string heroClass = EffectiveHeroClass(hero, stats);
            if (string.IsNullOrWhiteSpace(heroClass)) return 0;
            if (sameClass == null) sameClass = heroClass;
            else if (!string.Equals(sameClass, heroClass, StringComparison.OrdinalIgnoreCase)) return 0;
        }
        return 20;
    }

    private string EffectiveHeroClass(BattleUnit actor, BattleCombatStats stats)
    {
        return actor != null && druidForm.TryGetValue(actor, out string form) ? form : stats.ClassName;
    }

    private static bool IsSupportedAbility(BattleAbilityCatalog.Ability ability)
    {
        if (ability == null) return false;
        switch (ability.Effect)
        {
            case "BlockAttack": return ability.Scope == "SingleEnemy";
            case "Shield": case "Heal": case "Transform": return ability.Scope == "SingleAlly";
            case "Taunt": case "Resurrect": return ability.Scope == "Self";
            case "Buff": return ability.Scope == "OtherAllies";
            default: return false;
        }
    }

    private int AbilityCost(BattleUnit actor, BattleAbilityCatalog.Ability ability)
    {
        int useCount = 0;
        if (ability.Effect == "Resurrect") reviveActivations.TryGetValue(actor, out useCount);
        // Druid Transform is always free, even if an old XML asset is still assigned.
        if (ability.Effect == "Transform") return 0;
        return ability.ManaCost + useCount * ability.ManaEscalationPerUse;
    }

    private bool IsAbilityUsable(BattleUnit actor, BattleAbilityCatalog.Ability ability)
    {
        if (ability.Effect == "Resurrect") return !armedRevive.Contains(actor);
        // A successful Transform is the ONE transformation allowed this stage.
        // A wrong answer doesn't set druidForm, so a later attempt is allowed.
        if (ability.Effect == "Transform" && druidForm.ContainsKey(actor)) return false;
        if (ability.Effect == "Transform" || ability.Effect == "Buff")
        {
            foreach (BattleUnit h in heroes)
            {
                if (h == null || h == actor || !h.IsAlive) continue;
                if (ability.Effect == "Transform")
                {
                    BattleCombatStats stats = h.GetComponent<BattleCombatStats>();
                    if (stats == null || string.Equals(EffectiveHeroClass(h, stats), "Druid", StringComparison.OrdinalIgnoreCase))
                        continue;
                }
                return true;
            }
            return false;
        }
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

    private IEnumerator ExecuteSpecialAbility(BattleUnit actor, BattleCombatStats attacker,
        BattleAbilityCatalog.Ability ability, int cost)
    {
        // Self / group effects are committed immediately. Single-target effects after selection.
        List<BattleUnit> selected = new List<BattleUnit>();
        if (ability.Scope == "Self") selected.Add(actor);
        else if (ability.Scope == "OtherAllies")
        {
            foreach (BattleUnit h in heroes) if (h != null && h != actor && h.IsAlive) selected.Add(h);
        }
        else
        {
            List<BattleUnit> candidates = new List<BattleUnit>();
            List<BattleUnit> source = ability.Scope == "SingleEnemy" ? enemies : heroes;
            foreach (BattleUnit unit in source)
                if (unit != null && unit.IsAlive && (ability.Effect != "Transform" ||
                    (unit != actor && !string.Equals(EffectiveHeroClass(unit, unit.GetComponent<BattleCombatStats>()),
                        "Druid", StringComparison.OrdinalIgnoreCase))))
                    candidates.Add(unit);
            if (candidates.Count == 0) yield break;
            bool finished = false;
            List<BattleUnit> chosenTargets = null;
            bool selectingAlly = ability.Scope == "SingleAlly";
            if (selectingAlly) enemyOutlineHighlighter?.BeginAllyTargeting(candidates);
            Action<List<BattleUnit>> highlight = current =>
                enemyOutlineHighlighter?.SetSelectedTargets(current);
            targetSelector.OnSelectionChanged += highlight;
            targetSelector.Begin(candidates, 1, result => { chosenTargets = result; finished = true; });
            while (!finished && stageManager.IsInBattle && actor.IsAlive) yield return null;
            targetSelector.OnSelectionChanged -= highlight;
            targetSelector.Close();
            if (selectingAlly) enemyOutlineHighlighter?.EndAllyTargeting();
            else enemyOutlineHighlighter?.ClearSelectedTargets();
            if (chosenTargets == null || chosenTargets.Count == 0 || !actor.IsAlive || !stageManager.IsInBattle)
                yield break; // Cancel before commit costs no mana.
            selected = chosenTargets;
        }

        BattleQuestionBank.Question q = questionBank.Draw(attacker.Knowledge, questionDifficulty);
        if (q == null) yield break;
        if (manaManager == null || !manaManager.SpendMana(cost)) yield break;
        bool answered = false, correct = false;
        questionPanel.Show(q, value => { correct = value; answered = true; });
        while (!answered && stageManager.IsInBattle && actor.IsAlive) yield return null;
        questionPanel.CloseWithoutResult();
        if (!answered || !actor.IsAlive || !stageManager.IsInBattle) yield break;
        if (!correct)
        {
            Debug.Log($"{actor.name} {ability.Id}: incorrect answer; {cost} mana spent, no effect.", actor);
            yield break;
        }

        actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Ability);
        yield return new WaitForSeconds(reactionDuration);
        if (!actor.IsAlive || !stageManager.IsInBattle) yield break;
        BattleUnit target = selected.Count > 0 ? selected[0] : null;
        switch (ability.Effect)
        {
            case "BlockAttack":
                if (target != null && target.IsAlive)
                {
                    blockedEnemies.Add(target); // Reapplication refreshes, never stacks.
                    Debug.Log($"Assassin Block Attack applied to {target.name}; next attack will be skipped.", target);
                }
                break;
            case "Shield":
                if (target != null && target.IsAlive)
                {
                    shieldPercent[target] = ability.PowerPercent;
                    shieldEnemyTurns[target] = Mathf.Max(1, ability.Duration);
                    Debug.Log($"Shield on {target.name}: {ability.PowerPercent}% for {ability.Duration} enemy turns.", target);
                }
                break;
            case "Taunt":
                tauntingTank = actor;
                tauntEnemyTurns = Mathf.Max(1, ability.Duration);
                Debug.Log($"Taunt on {actor.name}: next enemy attack targets Tank.", actor);
                break;
            case "Buff":
                foreach (BattleUnit ally in selected)
                    if (ally != null && ally.IsAlive)
                        nextActionDamageBuff[ally] = ability.PowerPercent;
                Debug.Log($"Mage buff: +{ability.PowerPercent}% on other allies' next actions.", actor);
                break;
            case "Heal":
                if (target != null && target.IsAlive)
                {
                    BattleCombatStats targetStats = target.GetComponent<BattleCombatStats>();
                    if (targetStats != null)
                        targetStats.Heal(Mathf.RoundToInt(targetStats.MaxHp * ability.PowerPercent / 100f));
                }
                break;
            case "Resurrect":
                armedRevive.Add(actor);
                revivePercent[actor] = ability.PowerPercent;
                reviveActivations[actor] = reviveActivations.TryGetValue(actor, out int uses) ? uses + 1 : 1;
                Debug.Log($"Undead ritual armed on {actor.name}; revive at {ability.PowerPercent}% HP when killed.", actor);
                break;
            case "Transform":
                if (target != null && target.IsAlive)
                {
                    BattleCombatStats formStats = target.GetComponent<BattleCombatStats>();
                    if (formStats != null && !string.IsNullOrWhiteSpace(formStats.ClassName))
                    {
                        string newClass = EffectiveHeroClass(target, formStats);
                        if (!string.Equals(newClass, "Druid", StringComparison.OrdinalIgnoreCase))
                        {
                            druidForm[actor] = newClass;
                            // Visual component lives on the existing Druid root; do NOT replace BattleUnit.
                            BattleDruidVisual visual = actor.GetComponent<BattleDruidVisual>();
                            if (visual != null && !visual.ApplyForm(newClass, target.gameObject))
                                Debug.LogWarning($"Druid visual for {newClass} not configured. Combat form still works.", actor);
                            else if (visual == null)
                                Debug.LogWarning("BattleDruidVisual component is missing on the spawned Druid.", actor);
                            Debug.Log($"Druid {actor.name} transformed into {newClass} for this stage; base HP/Damage/Knowledge unchanged.", actor);
                        }
                    }
                }
                break;
        }
        if (actor.IsAlive) actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
    }

    // Shields decay once for each enemy turn (including a blocked attack).
    private void AdvanceEnemyTurnEffects()
    {
        if (tauntEnemyTurns > 0 && --tauntEnemyTurns == 0) tauntingTank = null;
        var shielded = new List<BattleUnit>(shieldEnemyTurns.Keys);
        foreach (BattleUnit ally in shielded)
        {
            int remaining = shieldEnemyTurns[ally] - 1;
            if (remaining <= 0) { shieldEnemyTurns.Remove(ally); shieldPercent.Remove(ally); }
            else shieldEnemyTurns[ally] = remaining;
        }
    }

    private int ApplyShield(BattleUnit defender, int damage)
    {
        if (defender != null && shieldPercent.TryGetValue(defender, out int reduction))
        {
            int mitigated = Mathf.RoundToInt(damage * (1f - Mathf.Clamp(reduction, 0, 100) / 100f));
            Debug.Log($"Shield absorbed {damage - mitigated} damage on {defender.name}.", defender);
            return mitigated;
        }
        return damage;
    }

    private IEnumerator EnemyTurn(BattleUnit actor)
    {
        // Resolve intended target before consuming the one-turn Taunt.
        BattleUnit target = tauntEnemyTurns > 0 && tauntingTank != null && tauntingTank.IsAlive
            ? tauntingTank : ChooseEnemyTarget(actor);
        // The turn loop expires active shields and Taunt after this enemy action.
        if (target == null) yield break;
        BattleCombatStats attacker = actor.GetComponent<BattleCombatStats>();
        BattleCombatStats defender = target.GetComponent<BattleCombatStats>();
        if (attacker == null || defender == null)
        {
            Debug.LogError("Enemy or targeted Hero has no XML combat stats.", this);
            yield break;
        }

        // Walk towards the SELECTED hero's original spawn point, stopping at
        // the distance configured for this enemy class (Role in enemy XML).
        BattleCharacterMovement movement = actor.GetComponent<BattleCharacterMovement>();
        if (movement != null)
        {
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
            Vector3 destination = heroPosition + approach.normalized * GetEnemyClassAttackDistance(attacker);
            yield return movement.ApproachCombatTarget(destination, target.transform);
        }
        if (!actor.IsAlive || !stageManager.IsInBattle || !target.IsAlive) yield break;
        // Wait at the destination while the player completes QTE and question.
        actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);

        // 1) Timed key press; 2) question from ENEMY knowledge, only if key succeeded.
        bool succeededKey = false;
        bool correctAnswer = false;
        if (reactionPanel != null)
        {
            reactionPanel.Begin(defenseReactionSeconds);
            while (!reactionPanel.IsResolved && stageManager.IsInBattle && actor.IsAlive && target.IsAlive)
                yield return null;
            succeededKey = reactionPanel.IsResolved && reactionPanel.Succeeded;
            reactionPanel.Hide();
        }
        else Debug.LogWarning("BattleReactionPanel is missing: defense fails, full damage applies.", this);

        if (succeededKey && questionBank != null && questionPanel != null &&
            questionBank.HasQuestions(attacker.Knowledge))
        {
            BattleQuestionBank.Question q = questionBank.Draw(attacker.Knowledge, questionDifficulty);
            if (q != null)
            {
                bool answered = false;
                questionPanel.Show(q, correct => { correctAnswer = correct; answered = true; });
                while (!answered && stageManager.IsInBattle && actor.IsAlive && target.IsAlive)
                    yield return null;
                questionPanel.CloseWithoutResult();
                if (!answered) yield break;
            }
        }
        else if (succeededKey)
            Debug.LogWarning($"No defense question available for ENEMY knowledge '{attacker.Knowledge}'. Full damage will apply.", this);

        if (!actor.IsAlive || !target.IsAlive || !stageManager.IsInBattle) yield break;

        // Play the enemy attack ONLY after the defense question/QTE is resolved.
        actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Attack);
        yield return new WaitForSeconds(reactionDuration);
        if (!actor.IsAlive || !target.IsAlive || !stageManager.IsInBattle) yield break;

        int incomingDamage = attacker.EffectiveDamage;
        string reaction = (defender.DefenseReaction ?? "").Trim();
        if (succeededKey && correctAnswer &&
            string.Equals(reaction, "Dodge", StringComparison.OrdinalIgnoreCase))
        {
            int reducedDamage = Mathf.RoundToInt(incomingDamage * defender.DefenseDamageTakenPercent / 100f);
            target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Dodge);
            defender.TakeDamage(ApplyShield(target, reducedDamage), true);
            Debug.Log($"Successful Dodge defense: {target.name} receives {reducedDamage}/{incomingDamage} damage.", this);
            yield return new WaitForSeconds(reactionDuration);
        }
        else if (succeededKey && correctAnswer &&
            string.Equals(reaction, "CounterAttack", StringComparison.OrdinalIgnoreCase))
        {
            target.Animation?.SetMotion(BattleCharacterAnimator.Motion.CounterAttack);
            int counterDamage = Mathf.RoundToInt(defender.Damage * defender.CounterDamagePercent / 100f);
            Debug.Log($"Successful CounterAttack: {target.name} takes 0 and counters for {counterDamage}.", this);
            yield return new WaitForSeconds(reactionDuration);
            if (target.IsAlive && actor.IsAlive) attacker.TakeDamage(counterDamage);
        }
        else
        {
            target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Hit);
            defender.TakeDamage(ApplyShield(target, incomingDamage), shieldPercent.ContainsKey(target));
            Debug.Log($"Failed defensive reaction: {target.name} takes full {incomingDamage} damage.", this);
            yield return new WaitForSeconds(reactionDuration);
        }

        if (target != null && target.IsAlive)
            target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
        if (actor != null && actor.IsAlive && stageManager.IsInBattle && movement != null)
            yield return movement.ReturnFromCombatTarget();
    }

    // Preferred-class roll is first; if that does not select a target,
    // the most injured Hero (by HP %) receives a 70%-style targeting roll.
    // Otherwise select a uniformly random alive Hero.
    private BattleUnit ChooseEnemyTarget(BattleUnit enemy)
    {
        var alive = new List<BattleUnit>();
        foreach (BattleUnit hero in heroes)
            if (hero != null && hero.IsAlive && hero.GetComponent<BattleCombatStats>() != null)
                alive.Add(hero);
        if (alive.Count == 0) return null;

        BattleCombatStats ai = enemy.GetComponent<BattleCombatStats>();
        if (ai == null) return alive[UnityEngine.Random.Range(0, alive.Count)];

        var preferred = new List<BattleUnit>();
        string[] classes = ai.PreferredTargetClasses.Split(',');
        foreach (BattleUnit hero in alive)
        {
            string className = hero.GetComponent<BattleCombatStats>().ClassName;
            foreach (string value in classes)
                if (!string.IsNullOrWhiteSpace(value) &&
                    string.Equals(value.Trim(), className, StringComparison.OrdinalIgnoreCase))
                {
                    preferred.Add(hero);
                    break;
                }
        }
        if (preferred.Count > 0 && UnityEngine.Random.Range(0, 100) < ai.PreferredClassChancePercent)
            return preferred[UnityEngine.Random.Range(0, preferred.Count)];

        BattleUnit weakest = alive[0];
        foreach (BattleUnit hero in alive)
            if (hero.GetComponent<BattleCombatStats>().HpPercent <
                weakest.GetComponent<BattleCombatStats>().HpPercent)
                weakest = hero;
        if (weakest.GetComponent<BattleCombatStats>().HpPercent < ai.LowHpThresholdPercent &&
            UnityEngine.Random.Range(0, 100) < ai.LowHpTargetChancePercent)
            return weakest;

        return alive[UnityEngine.Random.Range(0, alive.Count)];
    }

    private IEnumerator AnimateAndStrike(BattleUnit actor, List<BattleUnit> targets, int bonusDamagePercent = 0)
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
        yield return new WaitForSeconds(reactionDuration);

        // Ranged attacks against multiple targets resolve on the SAME frame.
        // Single-target ranged and melee attacks retain their original behavior.
        if (IsRangedHero(attacker, actor) && targets.Count > 1)
        {
            var counterTargets = new List<BattleUnit>();
            int damage = Mathf.RoundToInt(attacker.EffectiveDamage * (1f + bonusDamagePercent / 100f));

            foreach (BattleUnit target in targets)
            {
                if (target == null || !target.IsAlive) continue;
                BattleCombatStats defender = target.GetComponent<BattleCombatStats>();
                if (defender == null) continue;

                bool dodge = UnityEngine.Random.Range(0, 100) < defender.EffectiveDodgePercent;
                target.Animation?.SetMotion(dodge
                    ? BattleCharacterAnimator.Motion.Dodge
                    : BattleCharacterAnimator.Motion.Hit);

                if (!dodge)
                {
                    defender.TakeDamage(damage);
                    if (target != null && target.IsAlive &&
                        UnityEngine.Random.Range(0, 100) < defender.EffectiveCounterPercent)
                        counterTargets.Add(target);
                }
            }

            // All targets have reacted and received their damage before this wait.
            yield return new WaitForSeconds(reactionDuration);

            foreach (BattleUnit target in targets)
                if (target != null && target.IsAlive)
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);

            // Resolve counters together after the simultaneous ranged hit.
            // Counter damage still uses the original formula.
            if (actor.IsAlive && stageManager.IsInBattle && counterTargets.Count > 0)
            {
                foreach (BattleUnit target in counterTargets)
                    if (target != null && target.IsAlive)
                        target.Animation?.SetMotion(BattleCharacterAnimator.Motion.CounterAttack);

                yield return new WaitForSeconds(reactionDuration);

                foreach (BattleUnit target in counterTargets)
                {
                    if (target == null || !target.IsAlive || !actor.IsAlive) continue;
                    BattleCombatStats defender = target.GetComponent<BattleCombatStats>();
                    if (defender == null) continue;
                    int counterDamage = Mathf.RoundToInt(attacker.EffectiveDamage * defender.CounterDamagePercent / 100f);
                    attacker.TakeDamage(counterDamage);
                }

                foreach (BattleUnit target in counterTargets)
                    if (target != null && target.IsAlive)
                        target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
            }
        }
        else
        {
            foreach (BattleUnit target in targets)
            {
                if (target == null || !target.IsAlive) continue;
                BattleCombatStats defender = target.GetComponent<BattleCombatStats>();
                if (defender == null) continue;
                bool dodge = UnityEngine.Random.Range(0, 100) < defender.EffectiveDodgePercent;
                if (dodge)
                {
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Dodge);
                    yield return new WaitForSeconds(reactionDuration);
                }
                else
                {
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Hit);
                    defender.TakeDamage(Mathf.RoundToInt(attacker.EffectiveDamage * (1f + bonusDamagePercent / 100f)));
                    yield return new WaitForSeconds(reactionDuration);
                }
                if (target != null && target.IsAlive)
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
                if (!dodge && target != null && target.IsAlive && actor.IsAlive &&
                    UnityEngine.Random.Range(0, 100) < defender.EffectiveCounterPercent)
                {
                    target.Animation?.SetMotion(BattleCharacterAnimator.Motion.CounterAttack);
                    int counterDamage = Mathf.RoundToInt(attacker.EffectiveDamage * defender.CounterDamagePercent / 100f);
                    yield return new WaitForSeconds(reactionDuration);
                    attacker.TakeDamage(counterDamage);
                    if (target != null && target.IsAlive)
                        target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Idle);
                }
                if (!actor.IsAlive || !stageManager.IsInBattle) break;
            }
        }
        if (actor.IsAlive && stageManager.IsInBattle && movement != null)
            yield return movement.ReturnFromCombatTarget();
    }

    // Role is loaded from the enemy XML through BattleCombatStats.ClassName.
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
        string className = stats != null ? EffectiveHeroClass(actor, stats) : null;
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
                string.Equals(className.Trim(), EffectiveHeroClass(actor, stats), StringComparison.OrdinalIgnoreCase))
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
            int percent = revivePercent.TryGetValue(unit, out int saved) ? saved : 50;
            revivePercent.Remove(unit);
            if (stats != null && stats.Revive(percent))
            {
                Debug.Log($"Undead {unit.name} resurrected at {stats.Hp}/{stats.MaxHp} HP.", unit);
                // No turn queue removal: unit was revived during the same death event.
                return;
            }
        }
        shieldEnemyTurns.Remove(unit); shieldPercent.Remove(unit);
        nextActionDamageBuff.Remove(unit);
        if (druidForm.Remove(unit)) unit.GetComponent<BattleDruidVisual>()?.RestoreOriginal();
        armedRevive.Remove(unit); revivePercent.Remove(unit);
        if (tauntingTank == unit) { tauntingTank = null; tauntEnemyTurns = 0; }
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

    private void StopStageTurns(int stageId)
    {
        if (running != null) { StopCoroutine(running); running = null; }
        actionPanel?.Hide();
        targetSelector?.Close();
        enemyOutlineHighlighter?.ClearAll();
        questionPanel?.CloseWithoutResult();
        reactionPanel?.Hide();
        foreach (BattleUnit unit in heroes) CleanUnit(unit);
        foreach (BattleUnit unit in enemies) CleanUnit(unit);
        blockedEnemies.Clear();
        shieldEnemyTurns.Clear(); shieldPercent.Clear(); nextActionDamageBuff.Clear();
        // StopStageTurns runs at the END of each stage, before heroes walk again.
        // Restore the Druid model and animation for walking and next stage.
        foreach (BattleUnit druid in new List<BattleUnit>(druidForm.Keys))
            if (druid != null) druid.GetComponent<BattleDruidVisual>()?.RestoreOriginal();
        druidForm.Clear(); armedRevive.Clear(); revivePercent.Clear();
        tauntingTank = null; tauntEnemyTurns = 0;
        // Revive activations are tracked throughout this level, not reset between stages.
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
