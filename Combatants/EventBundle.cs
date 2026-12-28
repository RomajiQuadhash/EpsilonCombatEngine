using CoreMetrics;
using Meters;
using System.Numerics;
using Timeline;
using Timeline.OkazoOptionalProperties;

namespace Combatants
{
    /// <summary>
    /// What a Combatant needs from a bundle of events without knowing what kind of face it has.
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public interface IEventBundle<T> : ICombatCloneable where T : INumber<T>
    {
        /// <summary>
        /// True if the bundle stands for an animation, which changes the priorities it occurs with.
        /// </summary>
        bool IsAnim { get; }
        /// <summary>
        /// True once the first of its events has occurred (or it was started by hand).
        /// </summary>
        bool HasStarted { get; }
        /// <summary>
        /// True once the last of its events has finished, or End was called.
        /// </summary>
        bool HasEnded { get; }
        /// <summary>
        /// The events in it that haven't finished yet. Kept up to date even after it has ended.
        /// </summary>
        IReadOnlyCollection<Okazo<T>> Unfinished { get; }
        /// <summary>
        /// Ends the bundle now, whatever its events are doing.
        /// </summary>
        void End();
        /// <summary>
        /// Stops the bundle listening to its events, for good. For a bundle that was ended by hand, once nothing needs its Unfinished kept up to date any more.
        /// </summary>
        void StopListening();
        /// <summary>
        /// Puts one more event in the bundle, for something its action only makes once it is under way. Refused once the bundle has ended.
        /// </summary>
        void Add(Okazo<T> member);
        /// <summary>
        /// Makes a new bundle with the same face for a different set of events, to carry on after this one was ended.
        /// </summary>
        IEventBundle<T> CreateFollowUp(IEnumerable<Okazo<T>> members);
        /// <summary>
        /// This same bundle as an Okazo, which is what the timeline's AddEvent and AddPossibleEvent take.
        /// </summary>
        Okazo<T> AsOkazo { get; }
    }
    /// <summary>
    /// A set of events that belong together, such as everything one attack does to all of its targets. It does nothing to the combat.
    /// It is an event of its own that only marks the set for whatever draws the timeline, and it occurs twice:
    /// once when the first of its events occurs (the start), and once when the last of them has finished (the end).
    /// It doesn't work out when either will be. It has no time to occur at (Never) until one of the two has just happened, and then it is due at once.
    /// The face is whatever that drawing needs to know about the set.
    /// Like the other events that occur twice, LifeCyclePhase is Apply up to and during the start, Remove from then up to and during the end, and IsFinished is true after the end.
    /// So a bundle can also be one of the events in another bundle.
    /// A bundle that stands for an animation (IsAnim) occurs with the animation priorities and is otherwise the same.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    /// <typeparam name="F">Type of the data the bundle carries for display</typeparam>
    public class EventBundle<T, F> : Okazo<T>, IOkPriority, ITwoPhaseEvent, IEventBundle<T> where T : INumber<T>
    {
        /// <summary>
        /// What whoever draws the timeline needs to know about this set of events.
        /// </summary>
        public F Face { get; }
        /// <summary>
        /// What timeline all the events are on
        /// </summary>
        public Timeline<T> OwningTimeline { get; }
        private readonly List<Okazo<T>> _members = [];
        private readonly HashSet<Okazo<T>> _unfinished = [];
        /// <summary>
        /// Every event in the bundle, finished or not.
        /// </summary>
        public IReadOnlyList<Okazo<T>> Members => _members;
        /// <inheritdoc/>
        public IReadOnlyCollection<Okazo<T>> Unfinished => _unfinished;
        /// <inheritdoc/>
        public bool HasStarted { get; private set; }
        /// <inheritdoc/>
        public bool HasEnded { get; private set; }
        /// <summary>
        /// True from the bundle starting until it has occurred for that.
        /// </summary>
        private bool _startIsDue;
        /// <summary>
        /// True from the bundle ending until it has occurred for that. If the start is also due, the start goes first.
        /// </summary>
        private bool _endIsDue;
        /// <summary>
        /// Apply until it has occurred for its start, and Remove after that. While it is occurring, this is the one it is occurring for.
        /// </summary>
        public ApplyOrRemove LifeCyclePhase { get; private set; } = ApplyOrRemove.Apply;
        /// <summary>
        /// True once it has occurred for its end, or has ended without ever starting. After that it does nothing more.
        /// </summary>
        public bool IsFinished => HasEnded && !_startIsDue && !_endIsDue;
        ///<inheritdoc/>
        public Okazo<T> AsOkazo => this;
        /// <summary>
        /// True if this bundle stands for an animation: a whole sequence of events that playback shows as one thing playing out.
        /// It then occurs with the animation priorities (AnimPhaseStart and AnimPhaseEnd) and not the Complex ones. False unless it is set as the bundle is made.
        /// </summary>
        public bool IsAnim { get; init; }
        /// <summary>
        /// The start priority until it has occurred for its start, and the end priority after that:
        /// ComplexStart and ComplexEnd, or AnimPhaseStart and AnimPhaseEnd for a bundle that stands for an animation.
        /// </summary>
        public PriorityRank? Priority
        {
            get
            {
                if (LifeCyclePhase == ApplyOrRemove.Apply)
                {
                    return IsAnim ? PriorityRank.AnimPhaseStart : PriorityRank.ComplexStart;
                }
                return IsAnim ? PriorityRank.AnimPhaseEnd : PriorityRank.ComplexEnd;
            }
        }
        /// <summary>
        /// No time at all while the start or the end has happened and this hasn't occurred for it yet. Never the rest of the time.
        /// </summary>
        public override TimeOrNever<T> TimeRemaining
        {
            get => new(!_startIsDue && !_endIsDue);
            set { throw new InvalidOperationException("A bundle's time comes from its events."); }
        }
        /// <summary>
        /// True until it is finished. After that the timeline can throw it away.
        /// </summary>
        public override bool CouldOccur
        {
            get => !IsFinished;
            set { throw new InvalidOperationException("Whether a bundle can occur comes from its events."); }
        }
        /// <summary>
        /// Never. It is only there to be seen.
        /// </summary>
        public override bool HaltsInstantAction
        {
            get => false;
            set
            {
                //Setting it to what it already is has to be allowed, for anything that copies it across
                if (value)
                {
                    throw new InvalidOperationException("A bundle never halts instant action.");
                }
            }
        }
        /// <summary>
        /// Guarantee that there's at least one difference between two events
        /// UNLESS YOU'RE A UNIT TEST, NEVER SET THIS
        /// </summary>
        public override int UUID { get; set; } = Guid.NewGuid().GetHashCode();

        /// <summary>
        /// Makes a bundle of events and starts listening to them. The events can be anything on the timeline.
        /// Ones that occur twice (damage phases, stat changes, status effects) count as finished the second time, and anything else the first time it occurs.
        /// </summary>
        /// <remarks>Like other events, it isn't put on the timeline. Use AddEvent or AddPossibleEvent once it is made.</remarks>
        /// <param name="face">What to show for this set of events</param>
        /// <param name="owningTimeline">The timeline the events are for</param>
        /// <param name="members">The events. They don't have to be on the timeline yet</param>
        public EventBundle(F face, Timeline<T> owningTimeline, IEnumerable<Okazo<T>> members) : this(face, owningTimeline)
        {
            foreach (Okazo<T> member in members)
            {
                if (_unfinished.Add(member))
                {
                    _members.Add(member);
                    member.Occurring += OnMemberOccurring;
                }
            }
        }
        /// <summary>
        /// Constructor that only sets what it is given, for the public constructor and for clones. It has no events and listens to nothing.
        /// </summary>
        protected EventBundle(F face, Timeline<T> owningTimeline)
        {
            Face = face;
            OwningTimeline = owningTimeline;
        }
        /// <summary>
        /// One of the events is occurring. The first time any of them does, the bundle starts. When none of them has anything left to do, it ends.
        /// </summary>
        private void OnMemberOccurring(object sender, Okazo<T> okazo)
        {
            bool isItsLastTime = okazo switch
            {
                IStatusEvent<T> statusEvent => statusEvent.IsCancelled || statusEvent.LifeCyclePhase == ApplyOrRemove.Remove,
                ITwoPhaseEvent twoPhase => twoPhase.LifeCyclePhase == ApplyOrRemove.Remove,
                _ => true
            };
            if (isItsLastTime)
            {
                _unfinished.Remove(okazo);
            }
            if (HasEnded)
            {
                return; //Still kept up to date above, for whoever makes the follow up
            }
            Start();
            if (_unfinished.Count == 0)
            {
                End();
            }
        }
        /// <summary>
        /// Puts one more event in the bundle and starts listening to it. This is for an action that makes some of its events only once it is under way
        /// (an attack that works out its damage at the moment it starts, say), so a bundle is everything its action sets going, as it sets it going.
        /// The bundle then stays open until that event has finished too. If the event is already under way, the bundle starts at once.
        /// Adding one that is already in the bundle does nothing.
        /// </summary>
        /// <remarks>
        /// A bundle ends when the last of the events it has at that moment finishes. So an event that makes more for its own bundle as it occurs
        /// has to add them before it tells its listeners, or the bundle will have ended by then.
        /// </remarks>
        /// <param name="member">The event to add. It doesn't have to be on the timeline yet</param>
        /// <exception cref="InvalidOperationException">If the bundle has ended. Nothing is changed in that case</exception>
        public void Add(Okazo<T> member)
        {
            if (HasEnded)
            {
                throw new InvalidOperationException($"{this} has ended, so nothing more can be put in it");
            }
            if (_members.Contains(member))
            {
                return;
            }
            _members.Add(member);
            _unfinished.Add(member);
            member.Occurring += OnMemberOccurring;
            if (member is ITwoPhaseEvent { LifeCyclePhase: ApplyOrRemove.Remove, IsFinished: false })
            {
                Start();
            }
        }
        /// <summary>
        /// Starts the bundle now if it hasn't started, so that it is due to occur for its start.
        /// This happens by itself when the first event occurs. It is here for a follow up bundle whose events are already under way.
        /// </summary>
        public void Start()
        {
            if (HasStarted || HasEnded)
            {
                return;
            }
            HasStarted = true;
            _startIsDue = true;
        }
        /// <summary>
        /// Ends the bundle now, so that it is due to occur for its end (after occurring for its start, if it hasn't yet).
        /// This happens by itself when the last event finishes. Call it to end the bundle sooner (its combatant was Paused, say).
        /// A bundle that never started ends without occurring at all.
        /// </summary>
        public void End()
        {
            if (HasEnded)
            {
                return;
            }
            HasEnded = true;
            _endIsDue = HasStarted;
        }
        /// <summary>
        /// Stops listening to every event in the bundle, for good. Unfinished is not kept up to date after this.
        /// A bundle that was ended by hand goes on listening so that whoever makes its follow up can see what is still unfinished.
        /// Once that is done (or will never be), this has to be called: a bundle that nothing holds any more but that still listens to an event on the timeline
        /// can't be reached when the timeline is cloned, and rewiring that event then fails.
        /// A bundle that ended by itself has nothing unfinished left to listen to, so it doesn't need this.
        /// </summary>
        public void StopListening()
        {
            foreach (Okazo<T> member in _members)
            {
                member.Occurring -= OnMemberOccurring;
            }
        }
        /// <summary>
        /// Time passing changes nothing about it, since it has no time to count down.
        /// </summary>
        public override void OnAdvance(object? sender, T timeElapsed)
        {
        }
        /// <summary>
        /// Occurs for the start or for the end, whichever is due (the start first, if both are). It tells whoever is listening and does nothing else.
        /// After the start it goes back on the timeline to wait for the end.
        /// </summary>
        /// <exception cref="InvalidOperationException">If neither is due</exception>
        public override void Trigger()
        {
            if (!_startIsDue && !_endIsDue)
            {
                throw new InvalidOperationException("Events should only occur at time zero.");
            }
            InvokeOccurring();
            if (_startIsDue)
            {
                _startIsDue = false;
                LifeCyclePhase = ApplyOrRemove.Remove;
                //The timeline lets go of an event that has occurred, and this one has its end still to come
                OwningTimeline.AddPossibleEvent(this);
                return;
            }
            _endIsDue = false;
        }
        /// <summary>
        /// Makes a new bundle with the same face for a different set of events, to carry on after this one was ended.
        /// If any of those events is already under way, the new bundle starts at once.
        /// </summary>
        /// <remarks>Like other events, it isn't put on the timeline. Use AddEvent or AddPossibleEvent once it is made.</remarks>
        /// <param name="members">The events for the new bundle</param>
        public virtual EventBundle<T, F> CreateFollowUp(IEnumerable<Okazo<T>> members)
        {
            EventBundle<T, F> followUp = new(Face, OwningTimeline, members) { IsAnim = IsAnim };
            if (followUp._members.Any(member => member is ITwoPhaseEvent { LifeCyclePhase: ApplyOrRemove.Remove, IsFinished: false }))
            {
                followUp.Start();
            }
            return followUp;
        }
        IEventBundle<T> IEventBundle<T>.CreateFollowUp(IEnumerable<Okazo<T>> members) => CreateFollowUp(members);

        #region Cloning
        /// <summary>
        /// Clones this bundle with the clones of its events. The clone doesn't listen to them here. Rewiring the originals does that.
        /// </summary>
        /// <exception cref="UnrecoverableCloneException">If the owning timeline hasn't been cloned yet</exception>
        public override object Clone(CloneContext context)
        {
            if (context.TryGet(this, out EventBundle<T, F> existingClone))
            {
                return existingClone;
            }
            if (!context.TryGet(OwningTimeline, out Timeline<T> owningTimelineClone))
            {
                throw new UnrecoverableCloneException("Owning timeline must be cloned before cloning any events.");
            }
            EventBundle<T, F> clone = CreateEmptyForClone(owningTimelineClone, context);
            context.Register(this, clone);
            CopyPropertiesForClone(clone, context);
            return clone;
        }
        /// <summary>
        /// Makes a new instance of this class for the cloned timeline with this bundle's face and IsAnim, and nothing else.
        /// A subclass overrides this to make one of itself. IsAnim can only be set as the bundle is made, so that has to be here too.
        /// </summary>
        protected virtual EventBundle<T, F> CreateEmptyForClone(Timeline<T> owningTimeline, CloneContext context)
        {
            //A face that can be cloned is. Anything else is shared, the same as the face of a card.
            F face = Face is ICombatCloneable cloneableFace ? (F)cloneableFace.Clone(context) : Face;
            return new EventBundle<T, F>(face, owningTimeline) { IsAnim = IsAnim };
        }
        /// <summary>
        /// Fills in a clone to match this bundle. Override this (but always call base.CopyPropertiesForClone) in subclasses to copy any additional properties.
        /// </summary>
        /// <param name="clone">The new clone to modify. Already registered with the context</param>
        /// <param name="context">The clone context, for the clones of the events</param>
        protected virtual void CopyPropertiesForClone(EventBundle<T, F> clone, CloneContext context)
        {
            clone.UUID = UUID;
            foreach (Okazo<T> member in _members)
            {
                Okazo<T> memberClone = context.GetOrClone(member);
                clone._members.Add(memberClone);
                if (_unfinished.Contains(member))
                {
                    clone._unfinished.Add(memberClone);
                }
            }
            clone.HasStarted = HasStarted;
            clone.HasEnded = HasEnded;
            clone._startIsDue = _startIsDue;
            clone._endIsDue = _endIsDue;
            clone.LifeCyclePhase = LifeCyclePhase;
        }
        #endregion
        /// <summary>
        /// What the state of the bundle is
        /// </summary>
        /// <returns></returns>
        public override string ToString()
        {
            string state = IsFinished ? "finished" : HasEnded ? "ending" : HasStarted ? "under way" : "not started";
            return $"{GetType().Name} (UUID: {UUID}) of {_members.Count} events ({_unfinished.Count} unfinished), {state}, for {Face}";
        }
    }
}
