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

    [Header("Attack Destinations (scene Transforms)")]
    [SerializeField] private Transform defaultHeroAttackPoint;
    [SerializeField] private Transform defaultEnemyAttackPoint;
    [SerializeField] private Transform[] heroAttackPoints = new Transform[3];
    [SerializeField] private Transform[] enemyAttackPoints = new Transform[4];

    [Header("Combat V2 - assign in Inspector")]
    [SerializeField] private BattleCombatCatalog combatCatalog;
    [SerializeField] private BattleQuestionBank questionBank;
    [SerializeField] private BattleQuestionPanel questionPanel;
    [SerializeField] private BattleHeroActionPanel actionPanel;
    [SerializeField] private BattleTargetSelector targetSelector;
    [SerializeField] private BattleReactionPanel reactionPanel;
    [SerializeField, Min(0.1f)] private float defenseReactionSeconds = 2.5f;
    [SerializeField, Range(1, 5)] private int questionDifficulty = 1;
    [SerializeField, Min(0.1f)] private float reactionDuration = 0.45f;

    [Header("Turn Queue")]
    [SerializeField, Min(1)] private int previewTurnCount = 15;
    [SerializeField, Min(1)] private int refillAfterPlayed = 6;
    [SerializeField] private bool logTurns = true;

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
        if (combatCatalog == null) combatCatalog = FindFirstObjectByType<BattleCombatCatalog>();
        if (questionBank == null) questionBank = FindFirstObjectByType<BattleQuestionBank>();
        if (questionPanel == null) questionPanel = FindFirstObjectByType<BattleQuestionPanel>();
        if (actionPanel == null) actionPanel = FindFirstObjectByType<BattleHeroActionPanel>();
        if (targetSelector == null) targetSelector = FindFirstObjectByType<BattleTargetSelector>();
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
            if (logTurns) Debug.Log($"Turn {playedTurns.Count + 1}: {actor.Team} [{actor.Slot + 1}] {actor.name}", this);

            if (actor.Team == BattleUnit.Side.Hero)
                yield return HeroTurn(actor);
            else
                yield return EnemyTurn(actor);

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

        bool chosen = false, attack = false;
        actionPanel.Show(actor.name, () => { chosen = true; attack = true; }, () => { chosen = true; attack = false; });
        while (!chosen && stageManager.IsInBattle && actor.IsAlive) yield return null;
        actionPanel.Hide();
        if (!attack || !actor.IsAlive || !stageManager.IsInBattle) yield break;

        var targets = new List<BattleUnit>();
        foreach (BattleUnit e in enemies) if (e != null && e.IsAlive) targets.Add(e);
        if (targets.Count == 0) yield break;
        bool targetFinished = false;
        List<BattleUnit> selected = null;
        // Mage normal multi-target attack (up to three) follows the Abilities XML definition.
        int maxTargets = attacker.ClassName == "Mage" ? 3 : 1;
        targetSelector.Begin(targets, maxTargets, result => { selected = result; targetFinished = true; });
        while (!targetFinished && stageManager.IsInBattle && actor.IsAlive) yield return null;
        targetSelector.Close();
        if (selected == null || selected.Count == 0 || !actor.IsAlive || !stageManager.IsInBattle) yield break;

        BattleQuestionBank.Question q = questionBank.Draw(attacker.Knowledge, questionDifficulty);
        if (q == null) yield break;
        bool answered = false, correct = false;
        questionPanel.Show(q, value => { correct = value; answered = true; });
        while (!answered && stageManager.IsInBattle && actor.IsAlive) yield return null;
        questionPanel.CloseWithoutResult();
        if (!correct || !actor.IsAlive || !stageManager.IsInBattle)
        {
            Debug.Log($"Question {q.Id}: incorrect, hero turn ends without attack", this);
            yield break;
        }
        yield return AnimateAndStrike(actor, selected);
    }

    private IEnumerator EnemyTurn(BattleUnit actor)
    {
        BattleUnit target = ChooseEnemyTarget(actor);
        if (target == null) yield break;
        BattleCombatStats attacker = actor.GetComponent<BattleCombatStats>();
        BattleCombatStats defender = target.GetComponent<BattleCombatStats>();
        if (attacker == null || defender == null)
        {
            Debug.LogError("Enemy or targeted Hero has no XML combat stats.", this);
            yield break;
        }

        // Enemy movement and Attack animation stay exactly as in V2.
        BattleCharacterMovement movement = actor.GetComponent<BattleCharacterMovement>();
        if (movement != null) yield return movement.ApproachCombatTarget(ResolveDestination(actor));
        if (!actor.IsAlive || !stageManager.IsInBattle || !target.IsAlive) yield break;
        actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Attack);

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

        int incomingDamage = attacker.EffectiveDamage;
        string reaction = (defender.DefenseReaction ?? "").Trim();
        if (succeededKey && correctAnswer &&
            string.Equals(reaction, "Dodge", StringComparison.OrdinalIgnoreCase))
        {
            int reducedDamage = Mathf.RoundToInt(incomingDamage * defender.DefenseDamageTakenPercent / 100f);
            target.Animation?.SetMotion(BattleCharacterAnimator.Motion.Dodge);
            defender.TakeDamage(reducedDamage);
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
            defender.TakeDamage(incomingDamage);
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

    private IEnumerator AnimateAndStrike(BattleUnit actor, List<BattleUnit> targets)
    {
        BattleCharacterMovement movement = actor.GetComponent<BattleCharacterMovement>();
        if (movement != null) yield return movement.ApproachCombatTarget(ResolveDestination(actor));
        if (!actor.IsAlive || !stageManager.IsInBattle) yield break;
        actor.Animation?.SetMotion(BattleCharacterAnimator.Motion.Attack);
        yield return new WaitForSeconds(reactionDuration);
        BattleCombatStats attacker = actor.GetComponent<BattleCombatStats>();
        if (attacker == null) yield break;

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
                defender.TakeDamage(attacker.EffectiveDamage);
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
        if (actor.IsAlive && stageManager.IsInBattle && movement != null)
            yield return movement.ReturnFromCombatTarget();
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
        if (unit.Team == BattleUnit.Side.Enemy && enemySpawner != null)
            enemySpawner.ReportEnemyDefeated(unit.gameObject);

        // Remove all pre-scheduled turns of dead actors and regenerate from the
        // ACTUALLY played team cycles; preserve the max-two-team streak rule.
        heroPlayedInCycle.Remove(unit);
        enemyPlayedInCycle.Remove(unit);
        upcomingTurns.Clear();
        ResetScheduleFromPlayed();
        FillUpcoming(Mathf.Max(1, previewTurnCount));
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
        questionPanel?.CloseWithoutResult();
        reactionPanel?.Hide();
        foreach (BattleUnit unit in heroes) CleanUnit(unit);
        foreach (BattleUnit unit in enemies) CleanUnit(unit);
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
