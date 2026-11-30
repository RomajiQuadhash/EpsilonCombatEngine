using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;
using Timeline.OkazoOptionalProperties;
namespace Combatants_Test;

/// <summary>
/// Tests for the card that shows a combatant being knocked out, killed or revived by something that isn't an event on the timeline (CombatantStateCard),
/// and for KnockOut, which knocks a combatant out directly.
/// Occurring is what the card is for, so these tests look for it among the events that occurred.
/// </summary>
/// <remarks>Claude written, Romaji approved</remarks>
public class CombatantStateCardTests
{
    [Fact(DisplayName = "KnockOut knocks out a combatant that is up whatever its health, drops its turn, and puts a card for it on the timeline that occurs at once")]
    public void KnockOutDirectly()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 80, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        timeline.AddEvent(combatant.CreateTurn(0, 0, 5, PriorityRank.None, out TurnRetimeCard<int> retime));
        timeline.AddEvent(retime);
        Card<int, string> after = new(10, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;
        int turnsStarted = 0;
        combatant.TurnStarted += _ => turnsStarted++;

        Assert.True(combatant.KnockOut());

        Assert.True(combatant.IsKOd);
        Assert.Equal(0, combatant.Health);
        Assert.Equal(80, health.CurrentValue);
        Assert.Null(combatant.TurnCard);
        Assert.Null(combatant.PendingKnockOut);
        //Already down, so nothing more happens and no second card is made
        Assert.False(combatant.KnockOut());
        int clock = 0;
        List<(int time, CombatantStateChange change, PriorityRank? priority)> shown = [];
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is CombatantStateCard<int> card)
                {
                    Assert.Same(combatant, card.Combatant);
                    shown.Add((clock, card.Change, card.Priority));
                }
            }
            timeline.SetOpen();
        }
        Assert.Equal([(0, CombatantStateChange.KnockedOut, PriorityRank.PlayerKO)], shown);
        Assert.Equal(0, turnsStarted);
    }
    [Fact(DisplayName = "Health reaching 0 knocks a combatant out through its knock out event, with no card")]
    public void KnockOutEventNeedsNoCard()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 50, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        //1000 before Defense is 100, more than it has
        timeline.AddEvent(new InstantDamageEvent<int>(health, new Rational<long>(1000), 2, PriorityRank.InstantDamage, timeline));
        Card<int, string> after = new(10, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        int cards = 0;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                if (report.OccurredEvent is CombatantStateCard<int>)
                {
                    cards++;
                }
            }
            timeline.SetOpen();
        }
        Assert.True(combatant.IsKOd);
        Assert.Equal(0, cards);
    }
    [Fact(DisplayName = "Kill called directly puts a card for the death on the timeline, and killing one that is already dead doesn't put another")]
    public void KillDirectly()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 80, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { CanBeKilled = true };
        Card<int, string> after = new(10, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        Assert.True(combatant.Kill());
        Assert.True(combatant.Kill());

        int clock = 0;
        List<(int time, CombatantStateChange change, PriorityRank? priority)> shown = [];
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is CombatantStateCard<int> card)
                {
                    Assert.Same(combatant, card.Combatant);
                    shown.Add((clock, card.Change, card.Priority));
                }
            }
            timeline.SetOpen();
        }
        Assert.Equal([(0, CombatantStateChange.Died, PriorityRank.EnemyDeath)], shown);
    }
    [Fact(DisplayName = "Kill on a combatant that can't be killed changes nothing and puts no card on the timeline")]
    public void KillThatDoesNothingHasNoCard()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 80, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));

        Assert.False(combatant.Kill());

        Assert.DoesNotContain(timeline.PossibleEvents, e => e is CombatantStateCard<int>);
    }
    [Fact(DisplayName = "Bleeding to death is shown by the event for health reaching its lowest, with no card")]
    public void BleedingToDeathNeedsNoCard()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> targetHealth = new(timeline, 20, 0, 100, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { CanBeKilled = true };
        //10 health every 5, from 1. It dies at -10, which it reaches at 16.
        timeline.AddEvent(attacker.CreateBleed(target, new ModInstance<int, int>(100, 5), 1, 40));
        Card<int, string> after = new(30, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        int cards = 0;
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                if (report.OccurredEvent is CombatantStateCard<int>)
                {
                    cards++;
                }
            }
            timeline.SetOpen();
        }
        Assert.True(target.IsDead);
        Assert.Equal(0, cards);
    }
    [Fact(DisplayName = "A bleed ending with health at 0 or below knocks the combatant out and puts a card for it on the timeline at that moment")]
    public void BleedEndingBelowZeroHasACard()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> attackerDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> attackerHealth = new(timeline, 100, 0, 100, attackerDefense, new ModifierGroupCounter());
        Combatant<int> attacker = new(attackerHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        StatModificationMeter<int> targetDefense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        //A maximum of 1000, so it can go down to -100 before it dies
        HealthMeter<int> targetHealth = new(timeline, 20, 0, 1000, targetDefense, new ModifierGroupCounter());
        Combatant<int> target = new(targetHealth, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { CanBeKilled = true };
        //10 health every 5, from 1 to 16: 30 in all, leaving it at -10
        timeline.AddEvent(attacker.CreateBleed(target, new ModInstance<int, int>(100, 5), 1, 15));
        Card<int, string> after = new(30, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        after.Occurring += reached.OnTrigger;

        int clock = 0;
        List<(int time, CombatantStateChange change, PriorityRank? priority)> shown = [];
        while (reached.MostRecentEvent is null)
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is CombatantStateCard<int> card)
                {
                    Assert.Same(target, card.Combatant);
                    shown.Add((clock, card.Change, card.Priority));
                }
            }
            timeline.SetOpen();
        }
        Assert.True(target.IsKOd);
        Assert.Equal([(16, CombatantStateChange.KnockedOut, PriorityRank.EnemyKO)], shown);
    }
    [Fact(DisplayName = "Revive called directly puts a card for it on the timeline, and a revive card reviving doesn't add another")]
    public void ReviveDirectlyAndByCard()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 80, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6)) { IsPlayerControlled = true };
        Card<int, string> atFive = new(5, timeline, PriorityRank.None);
        timeline.AddEvent(atFive);
        Card<int, string> after = new(20, timeline, PriorityRank.None);
        timeline.AddEvent(after);
        MostRecentEventHolder<int> reached = new();
        atFive.Occurring += reached.OnTrigger;
        after.Occurring += reached.OnTrigger;

        combatant.KnockOut();
        Assert.True(combatant.Revive(40));

        int clock = 0;
        List<(int time, CombatantStateChange change)> shown = [];
        while (!ReferenceEquals(reached.MostRecentEvent, atFive))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is CombatantStateCard<int> card)
                {
                    shown.Add((clock, card.Change));
                }
            }
            timeline.SetOpen();
        }
        //The knock out's card goes before the revive's, as their priorities say
        Assert.Equal([(0, CombatantStateChange.KnockedOut), (0, CombatantStateChange.Revived)], shown);
        Assert.Equal(40, combatant.Health);

        //Knocked out again at 5, and brought back by a revive card at 9
        combatant.KnockOut();
        timeline.AddEvent(combatant.CreateReviveCard(4, 30));
        while (!ReferenceEquals(reached.MostRecentEvent, after))
        {
            foreach (StepReport<int> report in timeline.TakeSteps())
            {
                clock += report.AdvanceAmount;
                if (report.OccurredEvent is CombatantStateCard<int> card)
                {
                    shown.Add((clock, card.Change));
                }
            }
            timeline.SetOpen();
        }
        Assert.Equal(30, combatant.Health);
        Assert.Equal([(0, CombatantStateChange.KnockedOut), (0, CombatantStateChange.Revived), (5, CombatantStateChange.KnockedOut)], shown);
    }
    [Fact(DisplayName = "A cloned timeline has a clone of a state card that hasn't occurred yet, for the clone of its combatant")]
    public void CardIsCloned()
    {
        Timeline<int> timeline = new();
        MaxStatAggregator<int, SpeedMeter<int>> speeds = new();
        StatModificationMeter<int> defense = new(timeline, 10, new Rational<long>(-6), new Rational<long>(6));
        HealthMeter<int> health = new(timeline, 80, 0, 100, defense, new ModifierGroupCounter());
        Combatant<int> combatant = new(health, speeds, 10, new Rational<long>(-6), new Rational<long>(6));
        combatant.KnockOut();
        CombatantStateCard<int> card = Assert.IsType<CombatantStateCard<int>>(Assert.Single(timeline.PossibleEvents, e => e is CombatantStateCard<int>));

        CloneContext context = new();
        timeline.Clone(context);
        Combatant<int> combatantClone = (Combatant<int>)context.GetOrClone<AbstractCombatant<int>>(combatant);
        timeline.RewireAllEvents(context);

        Assert.True(context.TryGet(card, out CombatantStateCard<int> cardClone));
        Assert.NotSame(card, cardClone);
        Assert.Same(combatantClone, cardClone.Combatant);
        Assert.Equal(CombatantStateChange.KnockedOut, cardClone.Change);
        Assert.Equal(PriorityRank.EnemyKO, cardClone.Priority);
    }
}
