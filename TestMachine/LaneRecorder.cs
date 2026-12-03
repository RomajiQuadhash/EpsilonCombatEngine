using Combat;
using Combatants;
using Meters;
using System.Numerics;
using Timeline;

namespace TestMachine
{
    /// <summary>
    /// Keeps what happened to each combatant over time, for drawing it as a lane: key moments (a turn, a hit, a Guard change, going down) and how it stood in between
    /// (its Guard, whether damage or healing is running on it, whether it has a status, whether it is down).
    /// One keeps the real fight as it happens, and another is filled from a forecast for what is already on its way.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
    internal sealed class LaneRecorder<T> where T : INumber<T>
    {
        /// <summary>
        /// How a combatant stood from a moment on, until the next one that differs.
        /// </summary>
        /// <param name="Down">Knocked out or dead</param>
        /// <param name="Guard">Its Guard's state. Null for no Guard</param>
        /// <param name="Damage">Damage over time is running on it</param>
        /// <param name="Healing">Healing over time is running on it</param>
        /// <param name="Status">It has a status effect</param>
        public readonly record struct Standing(bool Down, GuardState? Guard, bool Damage, bool Healing, bool Status);
        /// <summary>
        /// A key moment: what it was, as one character, and how much it matters, so the most important wins when several fall in one column.
        /// </summary>
        public readonly record struct Moment(T Time, char Mark, int Weight);
        private readonly Dictionary<int, List<(T Time, Standing Standing)>> _standings = [];
        private readonly Dictionary<int, List<Moment>> _moments = [];
        /// <summary>
        /// A damage phase running on a combatant: when it started and ended, as far as this recorder saw.
        /// A phase started before a forecast was made has no start in the forecast's recorder, and one still running has no end in the real fight's,
        /// so the two are joined by the phase's UUID, which a clone keeps.
        /// </summary>
        public sealed class Phase(int slot)
        {
            public int Slot { get; } = slot;
            public bool HasStart { get; set; }
            public T Start { get; set; } = T.Zero;
            public bool HasEnd { get; set; }
            public T End { get; set; } = T.Zero;
        }
        private readonly Dictionary<int, Phase> _phases = [];
        /// <summary>
        /// Every damage phase seen, by the phase's UUID.
        /// </summary>
        public IReadOnlyDictionary<int, Phase> Phases => _phases;
        /// <summary>
        /// How each combatant stood, by slot, from each moment on, in time order.
        /// </summary>
        public IReadOnlyList<(T Time, Standing Standing)> StandingsOf(int slot) => _standings.TryGetValue(slot, out List<(T, Standing)>? standings) ? standings : [];
        /// <summary>
        /// The key moments of a combatant, by slot, in time order.
        /// </summary>
        public IReadOnlyList<Moment> MomentsOf(int slot) => _moments.TryGetValue(slot, out List<Moment>? moments) ? moments : [];
        /// <summary>
        /// Every key moment of every combatant.
        /// </summary>
        public IEnumerable<Moment> AllMoments => _moments.Values.SelectMany(moments => moments);
        /// <summary>
        /// Notes the key moments an event that occurred stands for. Call Sample afterwards for how things stand after it.
        /// </summary>
        public void NoteEvent(Combat<T> combat, Okazo<T> occurred, T time)
        {
            switch (occurred)
            {
                case TurnCard<T> turn:
                    Add(turn.Combatant.UUID, time, '>', 1);
                    break;
                case BeatEvent<T> { Face: ActionFace face } beat when !beat.IsAbandoned:
                    foreach (int target in face.TargetSlots.Where(slot => slot != face.UserSlot))
                    {
                        Add(target, time, '*', 2);
                    }
                    break;
                case GuardStateCard<T> { Face: GuardTransition.BecameStaggered } guard when OwnerOfHealth(combat, guard.Health) is Combatant<T> owner:
                    Add(owner.UUID, time, 'S', 3);
                    break;
                case GuardStateCard<T> { Face: GuardTransition.BecameBroken } guard when OwnerOfHealth(combat, guard.Health) is Combatant<T> owner:
                    Add(owner.UUID, time, 'B', 4);
                    break;
                case DamagePhaseEvent<T> phase when OwnerOfHealth(combat, phase.MeterAppliedTo) is Combatant<T> target:
                    if (!_phases.TryGetValue(phase.UUID, out Phase? seen))
                    {
                        _phases[phase.UUID] = seen = new Phase(target.UUID);
                    }
                    if (phase.IsFinished)
                    {
                        seen.HasEnd = true;
                        seen.End = time;
                    }
                    else
                    {
                        seen.HasStart = true;
                        seen.Start = time;
                    }
                    break;
                case IStatusEvent<T> { IsCancelled: false, IsFinished: false } status:
                    //The status's first letter, small, so it doesn't look like the capitals for the Guard and going down
                    Add(status.Target.UUID, time, char.ToLowerInvariant(status.Status.ToString()[0]), 1);
                    break;
            }
        }
        /// <summary>
        /// Notes a combatant going down or coming back.
        /// </summary>
        public void NoteState(StateChange<T> change, T time)
        {
            Add(change.Combatant.UUID, time, change.Now switch { CombatantState.Up => '^', CombatantState.Dead => 'D', _ => 'X' }, 5);
        }
        /// <summary>
        /// Notes how every combatant stands right now, for those that stand differently from the last time.
        /// </summary>
        public void Sample(Combat<T> combat, T time)
        {
            //What is running on whose health: the damage phases and heals that have started and not yet ended
            Dictionary<object, (bool Damage, bool Healing)> running = [];
            foreach (Okazo<T> pending in combat.Timeline.Events.Concat(combat.Timeline.PossibleEvents))
            {
                if (pending is TimedTempChange<T, int> { LifeCyclePhase: ApplyOrRemove.Remove, IsFinished: false } change)
                {
                    running.TryGetValue(change.MeterAppliedTo, out (bool Damage, bool Healing) now);
                    running[change.MeterAppliedTo] = change is DamagePhaseEvent<T> ? (true, now.Healing) : (now.Damage, true);
                }
            }
            foreach (Combatant<T> combatant in combat.Combatants)
            {
                running.TryGetValue(combatant.HealthMeter, out (bool Damage, bool Healing) onIt);
                Standing standing = new(!combatant.IsActive && (combatant.IsKOd || combatant.IsDead), combatant.HealthMeter.Guard is null ? null : combatant.HealthMeter.CurrentGuardState,
                    onIt.Damage, onIt.Healing, combatant.StatusEffects.Count > 0);
                if (!_standings.TryGetValue(combatant.UUID, out List<(T Time, Standing Standing)>? standings))
                {
                    _standings[combatant.UUID] = standings = [];
                }
                if (standings.Count == 0 || standings[^1].Standing != standing)
                {
                    standings.Add((time, standing));
                }
            }
        }
        /// <summary>
        /// Listens to a simulation and keeps what happens in it, then runs it to its end, as any forecast runs. It is how the lanes show what is already on its way.
        /// A simulation's times are counted from when it was made, so everything kept here is how far away it is, with 0 for now,
        /// while the recorder that keeps the real fight has the fight's own times. LaneFacts brings the two together.
        /// </summary>
        /// <param name="simulation">A clone made for this, which is run and then of no more use</param>
        public void Forecast(Combat<T> simulation)
        {
            Sample(simulation, T.Zero);
            simulation.EventOccurred += occurred =>
            {
                NoteEvent(simulation, occurred.Event, occurred.Time);
                Sample(simulation, occurred.Time);
            };
            simulation.CombatantStateChanged += change => NoteState(change, change.Time);
            simulation.RunToOutcome();
        }
        private void Add(int slot, T time, char mark, int weight)
        {
            if (!_moments.TryGetValue(slot, out List<Moment>? moments))
            {
                _moments[slot] = moments = [];
            }
            moments.Add(new Moment(time, mark, weight));
        }
        private static Combatant<T>? OwnerOfHealth(Combat<T> combat, object meter)
        {
            return combat.Combatants.FirstOrDefault(combatant => ReferenceEquals(combatant.HealthMeter, meter));
        }
    }
}
