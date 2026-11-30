using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combatants_Test;

/// <summary>
/// Tests for a Combatant's turn: how its speed stretches a length of time, the turn card and the card for the end of its attack that CreateTurn makes,
/// the turn being set again from the speed at the end of the attack, and both cards being held while the combatant is Paused.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatantTurnTests
{
    [Fact(DisplayName = "SpeedAdjusted stretches a time by how much slower than the fastest the combatant is, to the nearest time the timeline can hold")]
    public void SpeedAdjustedRoundsToNearest()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> fastDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> fastHealth = new(timeline, 100, 0, 100, fastDefense, new ModifierGroupCounter());
        Combatant<int> fast = new(fastHealth, speeds, 20, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        StatModificationMeter<int> slowDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> slowHealth = new(timeline, 100, 0, 100, slowDefense, new ModifierGroupCounter());
        //Speed 8 against 20, so everything takes it 5/2 as long
        Combatant<int> slow = new(slowHealth, speeds, 8, new Rational<long>(-6), new Rational<long>(6));

        Assert.Equal(7, fast.SpeedAdjusted(7));
        Assert.Equal(0, slow.SpeedAdjusted(0));
        Assert.Equal(5, slow.SpeedAdjusted(2));
        Assert.Equal(3, slow.SpeedAdjusted(1)); //2 and 1/2, and halves go up
        Assert.Equal(8, slow.SpeedAdjusted(3)); //7 and 1/2
        Assert.Throws<ArgumentOutOfRangeException>(() => slow.SpeedAdjusted(-1));
    }
    [Fact(DisplayName = "On a floating point timeline SpeedAdjusted gives the stretched time itself")]
    public void SpeedAdjustedOnAFloatingPointTimeline()
    {
        Timeline<double> timeline = new();
        MaxStatAggregator<double, SpeedMeter<double>> speeds = new();
        StatModificationMeter<double> fastDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<double> fastHealth = new(timeline, 100, 0, 100, fastDefense, new ModifierGroupCounter());
        Combatant<double> fast = new(fastHealth, speeds, 20, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        StatModificationMeter<double> slowDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<double> slowHealth = new(timeline, 100, 0, 100, slowDefense, new ModifierGroupCounter());
        Combatant<double> slow = new(slowHealth, speeds, 8, new Rational<long>(-6), new Rational<long>(6));

        Assert.Equal(2.5, slow.SpeedAdjusted(1.0));
        Assert.Equal(0.75, slow.SpeedAdjusted(0.3));
        Assert.Equal(0.3, fast.SpeedAdjusted(0.3));
    }
    [Fact(DisplayName = "CreateTurn puts the end of the attack after the stretched windup and the attack's own time, and the turn after the stretched delay, each rounded by itself")]
    public void CreateTurnEstimatesFromTheSpeedNow()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> fastDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> fastHealth = new(timeline, 100, 0, 100, fastDefense, new ModifierGroupCounter());
        Combatant<int> fast = new(fastHealth, speeds, 20, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        StatModificationMeter<int> slowDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> slowHealth = new(timeline, 100, 0, 100, slowDefense, new ModifierGroupCounter());
        //Speed 15 against 20, so everything takes it 4/3 as long
        Combatant<int> slow = new(slowHealth, speeds, 15, new Rational<long>(-6), new Rational<long>(6));
        Assert.Null(slow.TurnCard);

        TurnCard<int> turn = slow.CreateTurn(6, 10, 7, PriorityRank.None, out TurnRetimeCard<int> retime);

        //The windup of 6 becomes 8, so the attack ends at 18. The delay of 7 becomes 9 and 1/3, so 9.
        //(Stretching the 13 together would be 17 and 1/3, one less than the 8 and 9 that will really happen.)
        Assert.Equal(18, retime.TimeToEvent);
        Assert.Equal(27, turn.TimeToEvent);
        Assert.Same(slow, turn.Combatant);
        Assert.Same(slow, retime.Combatant);
        Assert.Equal(7, retime.BaseDelay);
        Assert.Equal(PriorityRank.ReturnAIControl, turn.Priority);
        Assert.Same(turn, slow.TurnCard);
        Assert.Same(retime, slow.TurnRetime);
        Assert.False(turn.IsHeld);
        //One turn at a time
        Assert.Throws<InvalidOperationException>(() => slow.CreateTurn(1, 1, 1, PriorityRank.None, out _));
        //A combatant a player controls gets the other priority
        Assert.Equal(PriorityRank.ReturnPlayerControl, fast.CreateTurn(1, 1, 1, PriorityRank.None, out _).Priority);
    }
    [Fact(DisplayName = "A speed change during the windup leaves the end of the attack where it was, and the delay after the attack uses the speed at that moment")]
    public void SpeedChangeOnlyMovesWhatHasNotStarted()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> fastDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> fastHealth = new(timeline, 100, 0, 100, fastDefense, new ModifierGroupCounter());
        Combatant<int> fast = new(fastHealth, speeds, 20, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        StatModificationMeter<int> slowDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> slowHealth = new(timeline, 100, 0, 100, slowDefense, new ModifierGroupCounter());
        Combatant<int> slow = new(slowHealth, speeds, 15, new Rational<long>(-6), new Rational<long>(6));
        //The attack ends at 18 and the turn is estimated for 27
        TurnCard<int> turn = slow.CreateTurn(6, 10, 7, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        Card<int, string> duringWindup = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(duringWindup);
        Card<int, string> afterAttack = new(19, timeline, PriorityRank.None);
        timeline.AddEvent(afterAttack);
        MostRecentEventHolder<int> reached = new();
        duringWindup.Occurring += reached.OnTrigger;
        afterAttack.Occurring += reached.OnTrigger;
        turn.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, duringWindup))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        //A third more speed makes it as fast as the fastest
        slow.Speed.AddInstantChange(new Rational<long>(1, 3));

        Assert.Equal(15, retime.TimeToEvent);
        Assert.Equal(24, turn.TimeToEvent);
        while (!ReferenceEquals(reached.MostRecentEvent, afterAttack))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //The attack ended at 18 as planned, and the delay of 7 is no longer stretched, so the turn is at 25 and not 27
        Assert.Null(slow.TurnRetime);
        Assert.Equal(6, turn.TimeToEvent);

        int waited = 0;
        while (!ReferenceEquals(reached.MostRecentEvent, turn))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                waited += report.AdvanceAmount;
            }
            timeline.SetOpen();
        }
        Assert.Equal(6, waited);
        Assert.Null(slow.TurnCard);
    }
    [Fact(DisplayName = "While a combatant is Paused its turn and the end of its attack are held, and both carry on afterwards with the time they had left")]
    public void PausedHoldsTheSchedule()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        //The only combatant, so nothing is stretched: the attack ends at 16 and the turn is at 23
        TurnCard<int> turn = combatant.CreateTurn(6, 10, 7, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        //Paused from 5 to 15
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Paused, null, 5, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> duringPause = new(10, timeline, PriorityRank.None);
        timeline.AddEvent(duringPause);
        Card<int, string> afterPause = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(afterPause);
        MostRecentEventHolder<int> reached = new();
        duringPause.Occurring += reached.OnTrigger;
        afterPause.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, duringPause))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(turn.IsHeld);
        Assert.True(retime.IsHeld);
        Assert.True(turn.TimeRemaining.IsNever);
        Assert.Equal(18, turn.TimeToEvent); //What it had left at 5, and still has
        Assert.Equal(11, retime.TimeToEvent);

        while (!ReferenceEquals(reached.MostRecentEvent, afterPause))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Both are 10 later than they were going to be: the attack ends at 26 and the turn is at 33
        Assert.False(turn.IsHeld);
        Assert.False(retime.IsHeld);
        Assert.Equal(6, retime.TimeToEvent);
        Assert.Equal(13, turn.TimeToEvent);
    }
    [Fact(DisplayName = "When a combatant is knocked out its turn and the end of its attack are dropped and never occur, and after a revive a new turn can be made")]
    public void KnockOutDropsTheTurn()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        //The attack would end at 16 and the turn would be at 23
        TurnCard<int> turn = combatant.CreateTurn(6, 10, 7, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        Card<int, string> knockOutAt = new(3, timeline, PriorityRank.None);
        timeline.AddEvent(knockOutAt);
        Card<int, string> longAfter = new(40, timeline, PriorityRank.None);
        timeline.AddEvent(longAfter);
        MostRecentEventHolder<int> reached = new();
        knockOutAt.Occurring += reached.OnTrigger;
        longAfter.Occurring += reached.OnTrigger;
        MostRecentEventHolder<int> scheduleOccurred = new();
        turn.Occurring += scheduleOccurred.OnTrigger;
        retime.Occurring += scheduleOccurred.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, knockOutAt))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        health.ApplyInstantDamage(new Rational<long>(10000));
        while (!ReferenceEquals(reached.MostRecentEvent, longAfter))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.True(combatant.IsKOd);
        Assert.True(turn.IsDropped);
        Assert.True(retime.IsDropped);
        Assert.Null(scheduleOccurred.MostRecentEvent);
        Assert.Null(combatant.TurnCard);
        Assert.Null(combatant.TurnRetime);

        Assert.True(combatant.Revive(50));
        Assert.Null(combatant.TurnCard);
        TurnCard<int> afterRevive = combatant.CreateTurn(0, 0, 5, PriorityRank.None, out _);
        Assert.Same(afterRevive, combatant.TurnCard);
    }
    [Fact(DisplayName = "When a combatant's turn card occurs it says its turn has started, and it has no turn scheduled from then on")]
    public void TurnStartedIsRaisedWhenTheTurnComes()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        List<(Combatant<int> who, bool hadATurnCard)> started = [];
        combatant.TurnStarted += who => started.Add((who, who.TurnCard is not null));
        //The turn is at 5
        TurnCard<int> turn = combatant.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        MostRecentEventHolder<int> reached = new();
        turn.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.Equal([(combatant, false)], started);
    }
    [Fact(DisplayName = "An Unaware combatant's turn passes without it saying so, and it gets a turn the moment it stops being Unaware")]
    public void UnawareMissesItsTurnUntilItEnds()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        int turnsStarted = 0;
        combatant.TurnStarted += _ => turnsStarted++;
        //The turn is at 5, in the middle of being Unaware from 2 to 12
        TurnCard<int> turn = combatant.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Unaware, null, 2, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> whileUnaware = new(8, timeline, PriorityRank.None);
        timeline.AddEvent(whileUnaware);
        Card<int, string> justBeforeItEnds = new(11, timeline, PriorityRank.None);
        timeline.AddEvent(justBeforeItEnds);
        Card<int, string> afterItEnds = new(13, timeline, PriorityRank.None);
        timeline.AddEvent(afterItEnds);
        MostRecentEventHolder<int> reached = new();
        whileUnaware.Occurring += reached.OnTrigger;
        justBeforeItEnds.Occurring += reached.OnTrigger;
        afterItEnds.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, whileUnaware))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(0, turnsStarted);
        Assert.Null(combatant.TurnCard);

        while (!ReferenceEquals(reached.MostRecentEvent, justBeforeItEnds))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(0, turnsStarted);

        while (!ReferenceEquals(reached.MostRecentEvent, afterItEnds))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //It took its turn at 12, when Unaware ended
        Assert.Equal(1, turnsStarted);
        Assert.Null(combatant.TurnCard);
    }
    [Fact(DisplayName = "A combatant that stops being Unaware before its turn keeps the turn it had")]
    public void UnawareEndingBeforeTheTurnChangesNothing()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        int turnsStarted = 0;
        combatant.TurnStarted += _ => turnsStarted++;
        //The turn is at 20, after being Unaware from 2 to 12
        TurnCard<int> turn = combatant.CreateTurn(0, 0, 20, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Unaware, null, 2, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> afterUnaware = new(15, timeline, PriorityRank.None);
        timeline.AddEvent(afterUnaware);
        MostRecentEventHolder<int> reached = new();
        afterUnaware.Occurring += reached.OnTrigger;
        turn.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, afterUnaware))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Same(turn, combatant.TurnCard);
        Assert.Equal(5, turn.TimeToEvent);
        Assert.Equal(0, turnsStarted);

        while (!ReferenceEquals(reached.MostRecentEvent, turn))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Equal(1, turnsStarted);
    }
    [Fact(DisplayName = "Whoever listens for a combatant's turn starting isn't carried over to its clone")]
    public void CloneStartsWithNobodyListeningForItsTurn()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        List<Combatant<int>> started = [];
        combatant.TurnStarted += started.Add;
        //The turn is at 5
        TurnCard<int> turn = combatant.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        MostRecentEventHolder<int> reached = new();
        turn.Occurring += reached.OnTrigger;

        CloneContext context = new();
        timeline.Clone(context);
        Combatant<int> combatantClone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(combatant);
        MostRecentEventHolder<int> reachedClone = context.GetOrClone(reached);
        timeline.RewireAllEvents(context);
        Assert.True(context.TryGet(timeline, out Timeline<int> timelineClone));
        Assert.True(combatantClone.IsPlayerControlled);

        while (reachedClone.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timelineClone.TakeSteps()) { }
            timelineClone.SetOpen();
        }
        //The clone's turn came, and nobody was told
        Assert.Null(combatantClone.TurnCard);
        Assert.Empty(started);

        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Same(combatant, Assert.Single(started));
    }
    [Fact(DisplayName = "A cloned combatant has clones of its turn card and of the card for the end of its attack, and they set the clone's turn from the clone's speed")]
    public void CloneHasItsOwnSchedule()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> fastDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> fastHealth = new(timeline, 100, 0, 100, fastDefense, new ModifierGroupCounter());
        Combatant<int> fast = new(fastHealth, speeds, 20, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        StatModificationMeter<int> slowDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> slowHealth = new(timeline, 100, 0, 100, slowDefense, new ModifierGroupCounter());
        Combatant<int> slow = new(slowHealth, speeds, 15, new Rational<long>(-6), new Rational<long>(6));
        //The attack ends at 18 and the turn is estimated for 27
        TurnCard<int> turn = slow.CreateTurn(6, 10, 7, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        Card<int, string> afterAttack = new(19, timeline, PriorityRank.None);
        timeline.AddEvent(afterAttack);
        MostRecentEventHolder<int> reached = new();
        afterAttack.Occurring += reached.OnTrigger;

        CloneContext context = new();
        timeline.Clone(context);
        context.GetOrClone<AbstractCombatant<int>>(fast);
        Combatant<int> slowClone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(slow);
        MostRecentEventHolder<int> reachedClone = context.GetOrClone(reached);
        timeline.RewireAllEvents(context);
        Assert.True(context.TryGet(timeline, out Timeline<int> timelineClone));
        Assert.True(context.TryGet(turn, out TurnCard<int> turnClone));
        Assert.True(context.TryGet(retime, out TurnRetimeCard<int> retimeClone));
        Assert.Same(turnClone, slowClone.TurnCard);
        Assert.Same(retimeClone, slowClone.TurnRetime);
        Assert.Same(slowClone, turnClone.Combatant);
        Assert.Same(slowClone, retimeClone.Combatant);

        //Only the clone becomes as fast as the fastest
        slowClone.Speed.AddInstantChange(new Rational<long>(1, 3));
        while (reachedClone.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timelineClone.TakeSteps()) { }
            timelineClone.SetOpen();
        }
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.Equal(6, turnClone.TimeToEvent); //At 25
        Assert.Equal(8, turn.TimeToEvent);      //At 27, as estimated
        Assert.Null(slowClone.TurnRetime);
        Assert.Null(slow.TurnRetime);
    }
    [Fact(DisplayName = "A turn card puts its combatant in the turn holder when it occurs, and the next turn can't start until the holder is cleared")]
    public void TurnCardClaimsTheSharedHolder()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        CurrentTurnHolder<AbstractCombatant<int>> holder = new();
        StatModificationMeter<int> firstDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> firstHealth = new(timeline, 100, 0, 100, firstDefense, new ModifierGroupCounter());
        Combatant<int> first = new(firstHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { TurnHolder = holder };
        StatModificationMeter<int> secondDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> secondHealth = new(timeline, 100, 0, 100, secondDefense, new ModifierGroupCounter());
        Combatant<int> second = new(secondHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { TurnHolder = holder };
        AbstractCombatant<int>? heldWhenFirstStarted = null;
        first.TurnStarted += who => heldWhenFirstStarted = who.TurnHolder.Current;
        //Turns at 5 and at 8
        TurnCard<int> firstTurn = first.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> firstRetime);
        timeline.AddEvent(firstTurn);
        timeline.AddEvent(firstRetime);
        TurnCard<int> secondTurn = second.CreateTurn(0, 0, 8, PriorityRank.None, out TurnRetimeCard<int> secondRetime);
        timeline.AddEvent(secondTurn);
        timeline.AddEvent(secondRetime);
        MostRecentEventHolder<int> reached = new();
        firstTurn.Occurring += reached.OnTrigger;
        secondTurn.Occurring += reached.OnTrigger;
        Assert.Same(holder, first.TurnHolder);
        Assert.Null(holder.Current);

        while (!ReferenceEquals(reached.MostRecentEvent, firstTurn))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //Already there by the time the combatant says its turn has started
        Assert.Same(first, heldWhenFirstStarted);
        Assert.Same(first, holder.Current);

        //Nobody cleared it, so the second combatant's turn has nowhere to go
        Assert.Throws<TurnClashException>(() =>
        {
            while (!ReferenceEquals(reached.MostRecentEvent, secondTurn))
            {
                foreach (StepReport<int> _ in timeline.TakeSteps()) { }
                timeline.SetOpen();
            }
        });
    }
    [Fact(DisplayName = "Once the turn holder is cleared, the next combatant to have a turn takes it")]
    public void ClearedHolderGoesToTheNextTurn()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        CurrentTurnHolder<AbstractCombatant<int>> holder = new();
        StatModificationMeter<int> firstDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> firstHealth = new(timeline, 100, 0, 100, firstDefense, new ModifierGroupCounter());
        Combatant<int> first = new(firstHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { TurnHolder = holder };
        StatModificationMeter<int> secondDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> secondHealth = new(timeline, 100, 0, 100, secondDefense, new ModifierGroupCounter());
        Combatant<int> second = new(secondHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { TurnHolder = holder };
        //Turns at 5 and at 8
        TurnCard<int> firstTurn = first.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> firstRetime);
        timeline.AddEvent(firstTurn);
        timeline.AddEvent(firstRetime);
        TurnCard<int> secondTurn = second.CreateTurn(0, 0, 8, PriorityRank.None, out TurnRetimeCard<int> secondRetime);
        timeline.AddEvent(secondTurn);
        timeline.AddEvent(secondRetime);
        MostRecentEventHolder<int> reached = new();
        firstTurn.Occurring += reached.OnTrigger;
        secondTurn.Occurring += reached.OnTrigger;
        while (!ReferenceEquals(reached.MostRecentEvent, firstTurn))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        holder.Clear();
        while (!ReferenceEquals(reached.MostRecentEvent, secondTurn))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.Same(second, holder.Current);
    }
    [Fact(DisplayName = "An Unaware combatant's turn card doesn't take the turn holder")]
    public void UnawareLeavesTheHolderAlone()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 100, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //The turn is at 5, in the middle of being Unaware from 2 to 12
        TurnCard<int> turn = combatant.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> retime);
        timeline.AddEvent(turn);
        timeline.AddEvent(retime);
        timeline.AddEvent(new StatusCard<int>(combatant, StatusEffects.Unaware, null, 2, 10, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> whileUnaware = new(8, timeline, PriorityRank.None);
        timeline.AddEvent(whileUnaware);
        Card<int, string> afterItEnds = new(13, timeline, PriorityRank.None);
        timeline.AddEvent(afterItEnds);
        MostRecentEventHolder<int> reached = new();
        whileUnaware.Occurring += reached.OnTrigger;
        afterItEnds.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, whileUnaware))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.Null(combatant.TurnHolder.Current);

        while (!ReferenceEquals(reached.MostRecentEvent, afterItEnds))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        //The turn it was given when Unaware ended put it in the holder
        Assert.Same(combatant, combatant.TurnHolder.Current);
    }
    [Fact(DisplayName = "Cloned combatants share the clone of the turn holder, which holds the clone of the combatant that was in it")]
    public void CloneSharesTheClonedHolder()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        CurrentTurnHolder<AbstractCombatant<int>> holder = new();
        StatModificationMeter<int> firstDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> firstHealth = new(timeline, 100, 0, 100, firstDefense, new ModifierGroupCounter());
        Combatant<int> first = new(firstHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { TurnHolder = holder };
        StatModificationMeter<int> secondDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> secondHealth = new(timeline, 100, 0, 100, secondDefense, new ModifierGroupCounter());
        Combatant<int> second = new(secondHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { TurnHolder = holder };
        //The first combatant's turn is at 5
        TurnCard<int> firstTurn = first.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> firstRetime);
        timeline.AddEvent(firstTurn);
        timeline.AddEvent(firstRetime);
        MostRecentEventHolder<int> reached = new();
        firstTurn.Occurring += reached.OnTrigger;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        CloneContext context = new();
        timeline.Clone(context);
        Combatant<int> firstClone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(first);
        Combatant<int> secondClone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(second);
        context.GetOrClone(reached);
        timeline.RewireAllEvents(context);

        Assert.NotSame(holder, firstClone.TurnHolder);
        Assert.Same(firstClone.TurnHolder, secondClone.TurnHolder);
        Assert.Same(firstClone, firstClone.TurnHolder.Current);
        //Clearing the clone's holder leaves the real one as it was
        firstClone.TurnHolder.Clear();
        Assert.Same(first, holder.Current);
    }
    [Fact(DisplayName = "A combatant that is knocked out doesn't count as the fastest, and counts again when it is revived")]
    public void KnockedOutDoesNotCountForSpeed()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> fastDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> fastHealth = new(timeline, 100, 0, 100, fastDefense, new ModifierGroupCounter());
        Combatant<int> fast = new(fastHealth, speeds, 20, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> slowDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> slowHealth = new(timeline, 100, 0, 100, slowDefense, new ModifierGroupCounter());
        //Speed 15 against 20, so everything takes it 4/3 as long
        Combatant<int> slow = new(slowHealth, speeds, 15, new Rational<long>(-6), new Rational<long>(6));
        Card<int, string> after = new(1, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;
        Assert.Equal(8, slow.SpeedAdjusted(6));

        fastHealth.ApplyInstantDamage(new Rational<long>(10000));
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.True(fast.IsKOd);
        Assert.False(fast.Speed.IsCounted);
        Assert.Equal(6, slow.SpeedAdjusted(6));

        Assert.True(fast.Revive(50));
        Assert.True(fast.Speed.IsCounted);
        Assert.Equal(8, slow.SpeedAdjusted(6));
    }
    [Theory(DisplayName = "A combatant that is Paused or asleep doesn't count as the fastest for as long as that lasts, and a dead one never does again")]
    [InlineData(StatusEffects.Paused)]
    [InlineData(StatusEffects.Sleep)]
    public void IncapacitatedDoesNotCountForSpeed(StatusEffects status)
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> fastDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> fastHealth = new(timeline, 100, 0, 100, fastDefense, new ModifierGroupCounter());
        Combatant<int> fast = new(fastHealth, speeds, 20, new Rational<long>(-6), new Rational<long>(6)) { CanBeKilled = true };
        StatModificationMeter<int> slowDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> slowHealth = new(timeline, 100, 0, 100, slowDefense, new ModifierGroupCounter());
        Combatant<int> slow = new(slowHealth, speeds, 15, new Rational<long>(-6), new Rational<long>(6));
        //On from 2 to 7
        timeline.AddEvent(new StatusCard<int>(fast, status, null, 2, 5, PriorityRank.StatusEffectStart, PriorityRank.StatusEffectEnd, timeline));
        Card<int, string> during = new(4, timeline, PriorityRank.None);
        timeline.AddEvent(during);
        Card<int, string> after = new(8, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        during.Occurring += reached.OnTrigger;
        after.Occurring += reached.OnTrigger;

        while (!ReferenceEquals(reached.MostRecentEvent, during))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.True(fast.IsOtherwiseIncapacitated);
        Assert.Equal(6, slow.SpeedAdjusted(6));

        while (!ReferenceEquals(reached.MostRecentEvent, after))
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }
        Assert.False(fast.IsOtherwiseIncapacitated);
        Assert.Equal(8, slow.SpeedAdjusted(6));

        Assert.True(fast.Kill());
        Assert.Equal(6, slow.SpeedAdjusted(6));
    }
    [Fact(DisplayName = "Turns that come at the same moment go in order of their combatants' UUIDs, whatever the UUIDs of the cards are")]
    public void TurnsAtTheSameMomentGoByCombatant()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        CurrentTurnHolder<AbstractCombatant<int>> holder = new();
        StatModificationMeter<int> lowDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> lowHealth = new(timeline, 100, 0, 100, lowDefense, new ModifierGroupCounter());
        Combatant<int> low = new(lowHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { TurnHolder = holder, UUID = 1 };
        StatModificationMeter<int> highDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> highHealth = new(timeline, 100, 0, 100, highDefense, new ModifierGroupCounter());
        Combatant<int> high = new(highHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { TurnHolder = holder, UUID = 2 };
        List<int> started = [];
        low.TurnStarted += who => { started.Add(who.UUID); who.TurnHolder.Clear(); };
        high.TurnStarted += who => { started.Add(who.UUID); who.TurnHolder.Clear(); };
        //Both at 5. The cards' own UUIDs are set so that they alone would put the higher combatant first.
        TurnCard<int> highTurn = high.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> highRetime);
        highTurn.UUID = 1;
        TurnCard<int> lowTurn = low.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> lowRetime);
        lowTurn.UUID = 2;
        timeline.AddEvent(highTurn);
        timeline.AddEvent(highRetime);
        timeline.AddEvent(lowTurn);
        timeline.AddEvent(lowRetime);
        Card<int, string> after = new(6, timeline, PriorityRank.DebugLow);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> _ in timeline.TakeSteps()) { }
            timeline.SetOpen();
        }

        Assert.Equal([1, 2], started);
    }
}
