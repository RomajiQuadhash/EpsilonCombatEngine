using Combat;
using Combatants;
using CoreMetrics;
using Meters;
using Rationalz;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Timeline;

namespace TestMachine
{
    /// <summary>
    /// Writes a fight to the terminal as a timeline: one line per thing that happened, with its time, a mark for the kind of thing, and who it happened to.
    /// It also writes where everyone stands and what is already on its way, for a player deciding a turn.
    /// Everything comes from the combat's own events and timeline. Nothing here changes the fight.
    /// </summary>
    /// <remarks>
    /// The marks, so the key moments stand out when scanning down the left side:
    /// ">>" a combatant chose what to do, "**" a Guard changed, "!!" someone went down or came back, "+" and "-" a status or stat change starting and ending,
    /// "~" damage or healing over time starting or ending. Lines with no mark are the rest: hits, misses, an attack being over.
    /// It works with either kind of timeline: whole-number times are shown as they are, floating point ones to two places at most.
    /// Claude written, Romaji approved
    /// </remarks>
    /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
    internal sealed class FightLog<T> where T : INumber<T>
    {
        private readonly Combat<T> _combat;
        /// <summary>
        /// How long the fight has been going. A real combat doesn't count time, so this adds up what it says each time the timeline moves on.
        /// </summary>
        public T Now { get; private set; } = T.Zero;
        /// <summary>
        /// Whether stat multipliers are shown as the exact fractions they are. Set by --exact.
        /// </summary>
        public bool ExactRatios { get; }
        /// <summary>
        /// The rolls to hit of a beat that is occurring. They are raised while the beat applies its actions, before the beat itself is said to have occurred,
        /// so they are held and written under the beat's own line.
        /// </summary>
        private readonly List<string> _heldRolls = [];
        /// <summary>
        /// What has happened to each combatant so far, for drawing their lanes.
        /// </summary>
        public LaneRecorder<T> Lanes { get; } = new();
        /// <summary>
        /// A time for showing, at the scale times are shown at (TimeDisplay): as it is for a whole number, and to two places at most for one that isn't.
        /// </summary>
        public static string Show(T time)
        {
            return TimeDisplay.Of(time).ToString("0.##", CultureInfo.InvariantCulture);
        }
        public FightLog(Combat<T> combat, bool exactRatios)
        {
            _combat = combat;
            ExactRatios = exactRatios;
        }
        /// <summary>
        /// One line of the timeline.
        /// </summary>
        /// <param name="mark">What kind of thing it is (see the remarks on the class). Empty for none</param>
        /// <param name="who">Who it is about</param>
        /// <param name="what">What happened</param>
        private void Line(string mark, string who, string what)
        {
            Console.WriteLine($"{Show(Now),5} {mark,-2} {who,-10} {what}");
        }
        /// <summary>
        /// Starts listening to the combat, so that everything it says happened is written as it happens.
        /// </summary>
        public void Listen()
        {
            Lanes.Sample(_combat, Now);
            _combat.TimeAdvanced += amount =>
            {
                FlushRolls();
                Now += amount;
            };
            _combat.ActionCommitted += committed =>
            {
                //One thing a combatant chooses is several actions. Only the one that says what it chose gets a line, and anything that was refused.
                string who = _combat.NameOf(committed.Action.CombatantUUID);
                string? what = committed.Action switch
                {
                    BeatAction<T> { Order: 0 } beat => $"{beat.Face.Name}{At(beat.Face)}",
                    TakeTimeAction<T> wait when T.IsZero(wait.Windup) && T.IsZero(wait.OwnTime) => "waits",
                    EscapeAction<T> => "tries to run away",
                    _ => null,
                };
                if (!committed.Happened)
                {
                    Line("", who, $"can't ({what ?? committed.Action.GetType().Name}): {committed.WhyNot}");
                }
                else if (what is not null)
                {
                    Line(">>", who, what);
                }
            };
            _combat.AttackResolved += resolved =>
            {
                string how = !resolved.Hit ? "MISSES" : resolved.Quality switch { HitQuality.Barely => "barely hits", HitQuality.Direct => "hits DIRECTLY", _ => "hits" };
                _heldRolls.Add($"   {how} {_combat.NameOf(resolved.Target.UUID)} (hit rate {resolved.HitRate:P0})");
            };
            _combat.CombatantStateChanged += change =>
            {
                Lanes.NoteState(change, Now);
                FlushRolls();
                string now = change.Now switch { CombatantState.KnockedOut => "KNOCKED OUT", CombatantState.Dead => "DEAD", _ => "is back up" };
                Line("!!", _combat.NameOf(change.Combatant.UUID), now);
            };
            _combat.TurnSkipped += combatant =>
            {
                FlushRolls();
                Line("", _combat.NameOf(combatant.UUID), "turn passes");
            };
            _combat.EventOccurred += occurred =>
            {
                Lanes.NoteEvent(_combat, occurred.Event, Now);
                Lanes.Sample(_combat, Now);
                Write(occurred.Event);
            };
        }
        /// <summary>
        /// Writes the line for one event that occurred, if it is one worth a line.
        /// </summary>
        private void Write(Okazo<T> occurred)
        {
            switch (occurred)
            {
                case BeatEvent<T> { Face: ActionFace face } beat when !beat.IsAbandoned:
                    Line("", _combat.NameOf(face.UserSlot), $"{face.Name}{(beat.Order == 0 ? "" : $" (beat {beat.Order + 1})")} lands{At(face)}");
                    FlushRolls();
                    break;
                //A Guard that is Broken leaves Staggered on the way, which says nothing worth a line of its own
                case GuardStateCard<T> { Face: GuardTransition.LeftStaggered } guard when guard.Health.IsGuardBroken:
                    break;
                case GuardStateCard<T> guard when OwnerOfHealth(guard.Health) is Combatant<T> owner:
                    FlushRolls();
                    Line("**", Name(owner), $"Guard {Describe(guard.Face)}");
                    break;
                case EventBundle<T, ActionFace> { IsFinished: true } bundle:
                    FlushRolls();
                    Line("", _combat.NameOf(bundle.Face.UserSlot), $"{bundle.Face.Name} is over");
                    break;
                case IStatusEvent<T> { IsCancelled: false } status:
                    FlushRolls();
                    Line(status.IsFinished ? "-" : "+", Name(status.Target), status.IsFinished ? $"no longer {status.Status}" : $"{status.Status}{Until(status)}");
                    break;
                case TimedTempChange<T, int> change when OwnerOfHealth(change.MeterAppliedTo) is Combatant<T> owner:
                    FlushRolls();
                    string kind = change is DamagePhaseEvent<T> ? (change is BleedEvent<T> ? "bleeding" : "damage") : "healing";
                    string source = SourceOf(change);
                    Line("~", Name(owner), change.IsFinished ? $"{kind}{source} ends   ({FightLog<T>.Health(owner)})" : $"{kind}{source} starts, for {Show(change.ApplyTime)}   ({FightLog<T>.Health(owner)})");
                    break;
                case InstantDamageEvent<T> instant when OwnerOfHealth(instant.MeterAppliedTo) is Combatant<T> owner:
                    FlushRolls();
                    Line("", Name(owner), $"takes {instant.AppliedDamage} at once   ({FightLog<T>.Health(owner)})");
                    break;
                case TempInstantChange<T, Rational<long>> stat when TryGetStat(stat.MeterAppliedTo, out Combatant<T>? owner, out string statName):
                    FlushRolls();
                    Line(stat.IsFinished ? "-" : "+", Name(owner), stat.IsFinished ? $"{statName} change ends" : $"{statName} {(stat.Change > Rational<long>.Zero ? "up" : "down")}, for {Show(stat.ApplyTime)}");
                    break;
            }
        }
        /// <summary>
        /// Writes the rolls to hit that are being held for the beat they belong to.
        /// </summary>
        private void FlushRolls()
        {
            foreach (string roll in _heldRolls)
            {
                Console.WriteLine($"{"",5} {"",-2} {"",-10}{roll}");
            }
            _heldRolls.Clear();
        }
        private string Name(AbstractCombatant<T> combatant) => _combat.NameOf(combatant.UUID);
        /// <summary>
        /// " at" and who an attack was aimed at, or nothing for one aimed at its user.
        /// </summary>
        private string At(ActionFace face)
        {
            return face.TargetSlots.Count == 0 || face.TargetSlots.All(slot => slot == face.UserSlot) ? "" : " -> " + string.Join(", ", face.TargetSlots.Select(_combat.NameOf));
        }
        private static string Health(Combatant<T> combatant) => $"{combatant.Health}/{combatant.HealthMeter.MaxValue}";
        /// <summary>
        /// ", for" how long a status that has just started lasts, for one that ends at a set time. Nothing for one that ends when a meter reaches a value,
        /// since that has no time to give.
        /// </summary>
        private string Until(IStatusEvent<T> status)
        {
            return status is StatusCard<T> card && !card.TimeRemaining.IsNever ? $", for {Show(card.TimeRemaining.Time)}" : "";
        }
        private static string Describe(GuardTransition transition)
        {
            return transition switch
            {
                GuardTransition.BecameStaggered => "STAGGERED (the next damage to start will Break it)",
                GuardTransition.LeftStaggered => "no longer Staggered",
                GuardTransition.BecameBroken => "BROKEN (damage over time ignores it)",
                _ => "restored",
            };
        }
        /// <summary>
        /// The combatant a health meter belongs to, if it is anyone's in this combat.
        /// </summary>
        private Combatant<T>? OwnerOfHealth(object meter) => OwnerOfHealth(_combat, meter);
        private static Combatant<T>? OwnerOfHealth(Combat<T> combat, object meter)
        {
            return combat.Combatants.FirstOrDefault(combatant => ReferenceEquals(combatant.HealthMeter, meter));
        }
        /// <summary>
        /// Finds the combatant a stat meter belongs to, and which stat it is.
        /// </summary>
        /// <param name="meter">The meter</param>
        /// <param name="owner">The combatant it belongs to, if it is anyone's in this combat</param>
        /// <param name="statName">Which stat it is, if it is one</param>
        /// <returns>True if it is one of a combatant's stats</returns>
        private bool TryGetStat(object meter, [NotNullWhen(true)] out Combatant<T>? owner, out string statName) => TryGetStat(_combat, meter, out owner, out statName);
        private static bool TryGetStat(Combat<T> combat, object meter, [NotNullWhen(true)] out Combatant<T>? owner, out string statName)
        {
            foreach (Combatant<T> combatant in combat.Combatants)
            {
                foreach (KeyValuePair<CombatStats, StatModificationMeter<T>> stat in combatant.ChangeableStats)
                {
                    if (ReferenceEquals(stat.Value, meter) || stat.Key == CombatStats.Speed && ReferenceEquals(combatant.Speed, meter))
                    {
                        owner = combatant;
                        statName = stat.Key.ToString();
                        return true;
                    }
                }
            }
            owner = null;
            statName = "";
            return false;
        }
        /// <summary>
        /// " from" whose attack an event belongs to, found by the attack's bundle. Nothing if it belongs to none.
        /// </summary>
        private string SourceOf(Okazo<T> member) => SourceOf(_combat, member) is ActionFace face ? $" from {_combat.NameOf(face.UserSlot)}'s {face.Name}" : "";
        private static ActionFace? SourceOf(Combat<T> combat, Okazo<T> member)
        {
            foreach (Okazo<T> candidate in combat.Timeline.Events.Concat(combat.Timeline.PossibleEvents))
            {
                if (candidate is EventBundle<T, ActionFace> bundle && bundle.Members.Contains(member))
                {
                    return bundle.Face;
                }
            }
            return null;
        }
        /// <summary>
        /// Draws every combatant's lane: what has happened so far, and what a forecast of doing nothing says is already on its way.
        /// With --describe it is written as a list of what is on each lane and not drawn. With --discord it then waits for the player to continue.
        /// </summary>
        /// <param name="simulationBase">The combat as it is now, which is cloned for the forecast and not changed</param>
        /// <param name="actions">Actions to take first, to see the lanes as they would be with them, the way a game would preview a choice. Null for doing nothing</param>
        public void PrintLanes(Combat<T> simulationBase, IEnumerable<Combat.Action<T>>? actions = null)
        {
            LaneRecorder<T> future = new();
            Combat<T> simulation = (Combat<T>)simulationBase.CloneForSimulation();
            if (actions is not null)
            {
                simulation.TryCommitTogether(actions, out _);
            }
            future.Forecast(simulation);
            LaneFacts<T> facts = LaneFacts<T>.Gather(simulationBase, Lanes, future, Now);
            if (LaneDescription.On)
            {
                LaneDescription.Write(facts);
            }
            else
            {
                LaneChart<T>.Print(facts);
            }
            if (DiscordButtons.On)
            {
                //In Discord whatever is written next goes under the picture and pushes it up out of sight, so nothing is until the player says so
                DiscordButtons.OfferContinue();
                Console.Write("   Continue when you have seen it.");
                ConsoleLine.Read();
            }
        }
        /// <summary>
        /// Writes everyone in a combat as they stand: health, state, Guard, how soon each one's turn comes, stat changes, meters and statuses.
        /// </summary>
        public void PrintEveryone(Combat<T> combat)
        {
            int width = Math.Max(8, combat.Combatants.Max(c => combat.NameOf(c.UUID).Length));
            foreach (Combatant<T> combatant in combat.Combatants)
            {
                CombatantView<T> view = combat.View(combatant);
                //A stat at neutral isn't shown at all
                string stats = string.Join(" ", view.StatMultipliers.Where(stat => stat.Value != Rational<long>.One).Select(stat => $"{stat.Key} {AsRatio(stat.Value)}"));
                string meters = string.Join(" ", view.Meters.Select(meter => $"{meter.Key} {meter.Value}"));
                string statuses = string.Join(" ", view.Statuses.Keys.Select(status => status.ToString().ToUpperInvariant()));
                //Whether a bleed will kill is a forecast, and an ended fight can't be cloned to make one
                BleedOutlook outlook = combat.Timeline.Phase == TimelinePhase.Terminated ? (combatant.IsBleeding ? BleedOutlook.Bleeding : BleedOutlook.NotBleeding)
                    : combat.BleedOutlookFor(combatant);
                string bleeding = outlook switch { BleedOutlook.Fatal => " BLEEDING OUT", BleedOutlook.Bleeding => " bleeding", _ => "" };
                string guard = view.Guard is null ? "" : $" Guard {view.Guard}";
                string turn = view.HasTurnComing ? $" turn in {Show(view.TimeToTurn)}" : "";
                string state = view.State switch { CombatantState.KnockedOut => "KO", CombatantState.Dead => "DEAD", _ => "" };
                string side = view.IsPlayerControlled ? "*" : " ";
                Console.WriteLine($"   {side} {view.Name.PadRight(width)} {view.Health,4}/{view.MaxHealth,-4} {Bar(view.Health, view.MaxHealth)} {state,-4}{guard}{bleeding}{turn} {stats} {meters} {statuses}".TrimEnd());
            }
        }
        /// <summary>
        /// A health bar ten characters wide, so that how far each one has to go can be seen at a glance.
        /// </summary>
        private static string Bar(int health, int max)
        {
            int filled = max <= 0 ? 0 : (int)Math.Ceiling(10.0 * Math.Max(0, health) / max);
            return "[" + new string('#', filled) + new string('.', 10 - filled) + "]";
        }
        /// <summary>
        /// Writes what is already on its way in a combat, soonest first: attacks that will land, damage and statuses that will end, and turns.
        /// This is what is fixed already. Anyone who decides before then can add to it.
        /// </summary>
        public static void PrintUpcoming(Combat<T> combat)
        {
            //Held events have no time yet, and are listed last
            List<(bool Held, T Time, string What)> coming = [];
            foreach (Okazo<T> pending in combat.Timeline.Events.Concat(combat.Timeline.PossibleEvents).Distinct())
            {
                TimeOrNever<T> remaining = pending.TimeRemaining;
                bool held = remaining.IsNever;
                T temporalDistance = held ? T.Zero : remaining.Time;
                //What the event is, in words, or null for one that isn't worth a line
                string? what = null;
                switch (pending)
                {
                    case BeatEvent<T> { Face: ActionFace face } beat when !beat.IsAbandoned:
                    {
                        string user = combat.NameOf(face.UserSlot);
                        string whichBeat = beat.Order == 0 ? "" : $" (beat {beat.Order + 1})";
                        string heldNote = held ? " (held: Paused)" : "";
                        what = $"{user}'s {face.Name}{whichBeat} lands{At(combat, face)}{heldNote}";
                        break;
                    }
                    case TurnCard<T> turn:
                    {
                        string heldNote = held ? " (held)" : "";
                        what = $"{combat.NameOf(turn.Combatant.UUID)}'s turn{heldNote}";
                        break;
                    }
                    case DamagePhaseEvent<T> phase when !phase.IsFinished && OwnerOfHealth(combat, phase.MeterAppliedTo) is Combatant<T> owner:
                    {
                        string target = combat.NameOf(owner.UUID);
                        if (phase.LifeCyclePhase == ApplyOrRemove.Remove)
                        {
                            string kind = phase is BleedEvent<T> ? "bleeding" : "damage";
                            what = $"{kind} on {target}{Source(combat, phase)} ends";
                        }
                        else
                        {
                            what = $"damage on {target}{Source(combat, phase)} starts";
                        }
                        break;
                    }
                    case TimedTempChange<T, int> { IsFinished: false, LifeCyclePhase: ApplyOrRemove.Remove } heal when OwnerOfHealth(combat, heal.MeterAppliedTo) is Combatant<T> owner:
                        what = $"healing on {combat.NameOf(owner.UUID)}{Source(combat, heal)} ends";
                        break;
                    case StatusCard<T> { LifeCyclePhase: ApplyOrRemove.Remove, IsFinished: false, IsCancelled: false } status:
                        what = $"{status.Status} on {combat.NameOf(status.Target.UUID)} ends";
                        break;
                    case StatusCard<T> { LifeCyclePhase: ApplyOrRemove.Apply, IsFinished: false, IsCancelled: false } status:
                        what = $"{status.Status} on {combat.NameOf(status.Target.UUID)} starts";
                        break;
                    case TempInstantChange<T, Rational<long>> { IsFinished: false, LifeCyclePhase: ApplyOrRemove.Remove } stat when TryGetStat(combat, stat.MeterAppliedTo, out Combatant<T>? owner, out string statName):
                        what = $"{combat.NameOf(owner.UUID)}'s {statName} change ends";
                        break;
                }
                if (what is not null && (!held || pending is BeatEvent<T> or TurnCard<T>))
                {
                    coming.Add((held, temporalDistance, what));
                }
            }
            if (coming.Count == 0)
            {
                return;
            }
            Console.WriteLine("   Coming up:");
            foreach ((bool held, T time, string what) in coming.OrderBy(entry => entry.Held).ThenBy(entry => entry.Time).Take(14))
            {
                Console.WriteLine($"   {(held ? "?" : T.IsZero(time) ? "now" : "in " + Show(time)),7}  {what}");
            }
        }
        private static string At(Combat<T> combat, ActionFace face)
        {
            return face.TargetSlots.Count == 0 || face.TargetSlots.All(slot => slot == face.UserSlot) ? "" : " on " + string.Join(", ", face.TargetSlots.Select(combat.NameOf));
        }
        private static string Source(Combat<T> combat, Okazo<T> member)
        {
            return SourceOf(combat, member) is ActionFace face ? $" from {combat.NameOf(face.UserSlot)}'s {face.Name}" : "";
        }
        /// <summary>
        /// A stat multiplier written as a ratio, the way ExactRatios says: against 1 unless --exact was given.
        /// </summary>
        public string AsRatio(Rational<long> multiplier)
        {
            return ExactRatios ? $"{multiplier.Numerator}:{multiplier.Denominator}" : AsRatioToOne(multiplier);
        }
        /// <summary>
        /// A stat multiplier written against 1, which is how a player should see it: 1.40:1 for one that is raised, 1:1.40 for one lowered by as much, and 1:1 for neither.
        /// One side is always 1, so however many buffs and debuffs went into it, it reads as "this many times as much" or "one part in this many".
        /// </summary>
        private static string AsRatioToOne(Rational<long> multiplier)
        {
            if (multiplier == Rational<long>.One)
            {
                return "1:1";
            }
            if (multiplier.Numerator == 0)
            {
                return "0:1";
            }
            static string Rounded(Rational<long> number) => RationalConversion.FromRational<double>(number).ToString("F2", CultureInfo.CurrentCulture);
            return multiplier > Rational<long>.One ? $"{Rounded(multiplier)}:1" : $"1:{Rounded(Rational<long>.One / multiplier)}";
        }
    }
}
