using CoreMetrics;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace Timeline
{
    /// <summary>
    /// Represents a timeline for managing events in a combat scenario.
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class Timeline<T> : ICombatCloneable where T : INumber<T>
    {
        /// <summary>
        /// The current list of events on the timeline, sorted by time remaining.
        /// Re-sorted after every time advancement since one or more events may have changed their time remaining, and new events may have been added.
        /// </summary>
        public List<Okazo<T>> Events { get => _Events; private set { _Events = value; } }
        /// <summary>
        /// Direct access for ref function to Events
        /// </summary>
        private List<Okazo<T>> _Events;
        /// <summary>
        /// Any events that are at time Never but could occur at some point in the future, so they should be kept track of. This is separate from the main list of events since they don't have a time remaining that can be used to sort them, and they shouldn't be processed until they have a valid time remaining.
        /// </summary>
        public ISet<Okazo<T>> PossibleEvents { get => _PossibleEvents; private set { _PossibleEvents = value; } }
        /// <summary>
        /// Direct access for ref function to PossibleEvents
        /// </summary>
        private ISet<Okazo<T>> _PossibleEvents;
        /// <summary>
        /// If an event should occur immediately, this is set to that event so it can be processed in the InstantAction phase. Otherwise, this is null.
        /// Note that only one event can be processed per InstantAction phase, so this isn't a list.
        /// This is because one InstantActionEvent can cause another event to become instant, cause an event to no longer be instant, or change the order of other instant events.
        /// </summary>
        public Okazo<T>? InstantActionEvent { get; private set; }

        /// <summary>
        /// An event that is raised when the timeline advances. All events on the timeline should subscribe to this event so they can update their time remaining when time advances.
        /// </summary>
        public event Advance<T>? Advance;
        /// <summary>
        /// Status of the timeline, which determines what happens when Update is called and what actions are allowed. The timeline starts in the Open phase, and must be in the Open phase for events to be added or adjusted. 
        /// Calling Update will move the timeline through the phases in the order they are defined, with some exceptions for InstantAction phases that can occur multiple times between PostEffect and Display. 
        /// After Display, use "SetOpen" to set the timeline back to the Open phase to prepare for the next update.
        /// If the timeline is Terminated, the battle is over, so check the TerminationReason to see how it ended and display the timeline in its final state.
        /// </summary>
        public TimelinePhase Phase { get; private set; }
        /// <summary>
        /// Should be NotTerminated until the timeline is Terminated, at which point it indicates how the battle ended.
        /// You should always check this before deleting the timeline!
        /// </summary>
        public TerminationType TerminationReason { get; private set; }
        /// <summary>
        /// Makes a new empty timeline, ready to have events added to it. The timeline starts in the Open phase, and must be in the Open phase for events to be added or adjusted.
        /// </summary>
        public Timeline()
        {
            _Events = [];
            _PossibleEvents = new HashSet<Okazo<T>>();
        }

        #region Phase Handlers
        /// <summary>
        /// Use to return the timeline to the Open phase after Display.
        /// Only use after Display, since otherwise we're in the middle of processing events. (also it would throw an error)
        /// </summary>
        /// <remarks>Be careful who is using this function, since then the timeline can be run from this point on. (exact details TBD)</remarks>
        public void SetOpen()
        {
            PhaseValid([TimelinePhase.Display]);
            Phase = TimelinePhase.Open;
        }
        /// <summary>
        /// Terminates the timeline.
        /// </summary>
        /// <param name="reason">Why the timeline was terminated. Obviously, can't be "not terminated"</param>
        /// <exception cref="InvalidPhaseForActionException">Can't re-terminate execution.</exception>
        /// <exception cref="ArgumentException">If you try to have NotTerminated as a termination reason, enjoy your prize</exception>
        public void Terminate(TerminationType reason)
        {
            if (Phase == TimelinePhase.Terminated)
            {
                throw new InvalidPhaseForActionException("Timeline is already terminated.");
            }
            if (reason == TerminationType.NotTerminated)
            {
                throw new ArgumentException("Termination reason cannot be NotTerminated.");
            }
            Phase = TimelinePhase.Terminated;
            TerminationReason = reason;
        }
        #endregion
        #region Event Management
        /// <summary>
        /// General method for adding an event to the timeline. If the event is at time Never, it will be added to PossibleEvents, and if it has a valid time remaining, it will be added to Events. 
        /// You should use this method for any event that is being added during the Open phase, since it will put the event in the correct list based on its time remaining. 
        /// If you're adding an event during the InstantAction phase, you must use AddPossibleEvent instead, since events added during the InstantAction phase since only PossibleEvents can be run or modified then.
        /// </summary>
        /// <remarks>Try not to add events with negative time remaining since this causes the timeline to back up. Not necessarily always a bug, but should be avoided.</remarks>
        /// <param name="e"></param>
        public void AddEvent(Okazo<T> e)
        {
            PhaseValid([TimelinePhase.Open]);
            if (e.TimeRemaining.IsNever)
            {
                PossibleEvents.Add(e);
            }
            else
            {
                Events.Add(e);
            }
        }
        /// <summary>
        /// Always adds the event as a possible event. You should only use this for events added during another event, such as:
        /// *The Zeroed phase, during executing an event, where we want to set up an event caused by the event that just occurred, but we don't know if it will occur immediately or not, so we add it to PossibleEvents and let the InstantActionCheck handle it. (if we know it will occur immediately, we can just do the effects without the timeline)
        /// *An InstantAction event that is being added during the InstantAction phase. 
        /// If you're adding an event during the Open phase,you should probably use AddEvent instead, since it will put the event in the correct list based on its time remaining.
        /// </summary>
        /// <remarks>Try not to add events with negative time remaining since this causes the timeline to back up. Not necessarily always a bug, but should be avoided.</remarks>
        /// <param name="e"></param>
        public void AddPossibleEvent(Okazo<T> e)
        {
            PhaseValid([TimelinePhase.Open,TimelinePhase.Zeroed,TimelinePhase.InstantAction]);
            PossibleEvents.Add(e);
        }
        /// <summary>
        /// Removes an event from the timeline. Will not unsubscribe the event from the Advance event, so unsubscribe manually if you're not just going to delete the event entirely.
        /// During InstantAction or Zeroed, only PossibleEvents is checked. This can lead to returning false even if the event is on the timeline
        /// </summary>
        /// <param name="e"></param>
        /// <returns>True if the event was successfully removed; otherwise, false.</returns>
        public bool RemoveEvent(Okazo<T> e)
        {
            PhaseValid([TimelinePhase.Open, TimelinePhase.InstantAction, TimelinePhase.Zeroed]);
            if(Phase != TimelinePhase.Open)
            {
                // During the InstantAction or Zeroed phase, only PossibleEvents can be modified, so only try PossibleEvents.
                return PossibleEvents.Remove(e);
            }
            if (!Events.Remove(e))
                return PossibleEvents.Remove(e);
            return true;
        }
        #endregion
        #region Step Processing
        /// <summary>
        /// Goes through the phases of the timeline in order, processing events as necessary, until it reaches the Display phase or Terminated phase. 
        /// Yields a report after each step, which can be used to update the display of the timeline as it changes. 
        /// If the timeline is terminated, the battle is over, so check the TerminationReason to see how it ended and display the timeline in its final state.
        /// </summary>
        /// <returns>A report for each stage.</returns>
        public IEnumerable<StepReport<T>> TakeSteps()
        {
            while (Phase != TimelinePhase.Terminated && Phase != TimelinePhase.Display)
            {
                StepReport<T> curReport = new(Phase);
                Advance += curReport.OnAdvance; // Subscribe the report to the Advance event so it can track how much time has advanced during this step.
                switch (Phase) {
                    case TimelinePhase.Open:
                        // If we're being told to advance, time to close and Purge.
                        if (Purge())
                        {
                            Phase = TimelinePhase.Purged;
                        }
                        else
                        {
                            // If Purge returns false, there are no events left to process, so the battle is over. Terminate with the NoEvents reason.
                            Terminate(TerminationType.NoEvents);
                        }
                        break;
                    case TimelinePhase.Purged:
                        // Now, sort the events and move to the Sorted phase.
                        Events.Sort(); // This should sort by time remaining since Okazo<T> implements IComparable and should be compared by time remaining. No events are Never, so there won't be a NeverIsNotATime exception here.
                        Phase = TimelinePhase.Sorted;
                        break;
                    case TimelinePhase.Sorted:
                        // Move time forward so the next event to occur is at time zero, and move to the Zeroed phase.
                        Advance.Invoke(this, Events[0].TimeRemaining.Time); //This can't be never, since we should have purged it.
                        Phase = TimelinePhase.Zeroed;
                        break;
                    case TimelinePhase.Zeroed:
                        // Do the first event now that time is at zero, and move to the PostEffect phase to check for any consequences of this event.
                        Events[0].Trigger();
                        curReport.OccurredEvent=Events[0];
                        Events.RemoveAt(0);
                        if (Phase != TimelinePhase.Terminated) //The event may have terminated the timeline, which has to stay that way
                        {
                            Phase = TimelinePhase.PostEffect;
                        }
                        break;
                    case TimelinePhase.PostEffect:
                        // We've done the event and removed it from the list, but we haven't checked for any things that should happen immediately as a result of this event.
                        if (InstantActionCheck())
                        {
                            Phase = TimelinePhase.InstantAction;
                            curReport.InstantActionEvent = InstantActionEvent;
                        }
                        else
                        {
                            Phase = TimelinePhase.Cleaning;
                        }
                        break;
                    case TimelinePhase.InstantAction:
                        // Do the event that just was added...
                        if (InstantActionEvent == null)
                        {
                            throw new InvalidOperationException("InstantActionEvent should have been set in the InstantActionCheck if we returned true, but it was null. Clearly someone forgot to set it.");
                        }
                        if (InstantActionEvent.TimeRemaining.Time != T.Zero)
                        {
                            Advance.Invoke(this, InstantActionEvent.TimeRemaining.Time); // This should rewind time so the InstantActionEvent is at time zero.
                        }
                        InstantActionEvent.Trigger();
                        curReport.OccurredEvent = InstantActionEvent;
                        InstantActionEvent = null;
                        if (Phase == TimelinePhase.Terminated)
                        {
                            break; //The event terminated the timeline, which has to stay that way
                        }
                        Phase = TimelinePhase.PostEffect; // Then go back to PostEffect to check for any more consequences of the original event or the new event, and repeat this process until there are no more instant actions to perform, at which point we can move to Cleaning.
                        break;
                    case TimelinePhase.Cleaning:
                        //Clean up the timeline, move all events that should be on the timeline from PossibleEvents to Events,
                        //move any events that are Never to PossibleEvents, and finally sort Events.
                        //Note that CouldOccur is NOT checked, since it is possible while in Open they become valid to occur.
                        //If they remain unable to occur, they will be removed in the next Purge phase.
                        //If that's too late, well, they can be removed manually during Open phase.
                        Clean();
                        Phase = TimelinePhase.Display;
                        break;
                }
                Advance -= curReport.OnAdvance; // Unsubscribe the report from the Advance event so it doesn't track time advancements during the next step.
                curReport.FinalPhase = Phase;
                curReport.EventBackup = [.. Events];
                curReport.PossibleEventBackup = new HashSet<Okazo<T>>(PossibleEvents);
                yield return curReport; 
            }
            yield break;
        }
        /// <summary>
        /// Purges events from the timeline, moving promotable events to the main list and handling events that could never occur.
        /// </summary>
        /// <returns>True if there are events left to process after purging, false otherwise.</returns>
        private bool Purge() {
            //Refactor into using the values directly and calling a public static function
            //This way it does the same thing as simulating purging, but to the actual values
            return Timeline<T>.SimulatePurge(ref _Events, ref _PossibleEvents);
        }
        /// <summary>
        /// Finds if any of the possible events should occur immediately, and if so, sets the InstantActionEvent to the earliest of these events, and removes it from PossibleEvents.
        /// If we hit an event that halts instant actions, we will not set the InstantActionEvent and will return false, so the timeline can move on.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown if there is already an instant action to process.</exception>
        /// <returns>True if an action was found and set as the InstantActionEvent, false otherwise.</returns>
        private bool InstantActionCheck()
        {
            if (InstantActionEvent != null)
            {
                throw new InvalidOperationException("There's already an instant action event to process. Don't look for another one.");
            }
            // Keep track of the earliest time remaining among the possible events
            TimeOrNever<T> timeToBeat = new(false);
            foreach (Okazo<T> e in PossibleEvents)
            {
                if (e.TimeRemaining.CompareTo(timeToBeat) > 0) //Note that if e.TimeRemaining is Never, then it will be greater than timeToBeat, so we don't need to check for that explicitly.
                {
                    // If e is later than the timeToBeat, then it is positive, less negative than the current InstantActionEvent, or it is never.
                    continue;
                }
                if (InstantActionEvent != null && InstantActionEvent.CompareTo(e) < 0)
                {
                    // If we already have a InstantActionEvent and it sorts earlier than e, then we should keep the current InstantActionEvent
                    continue;
                }
                timeToBeat = e.TimeRemaining;
                InstantActionEvent = e;
            }
            if (InstantActionEvent == null)
            {
                return false;
            }
            if (InstantActionEvent.HaltsInstantAction)
            {
                //We should not process an Instant Action if we find one that halts Instant actions. Act like we found nothing
                InstantActionEvent = null;
                return false;
            }
            // Remove the InstantActionEvent from PossibleEvents, since it's now happening.
            PossibleEvents.Remove(InstantActionEvent);
            return true;
        }

        /// <summary>
        /// Cleans up the events by promoting any promotable events from PossibleEvents to Events, sorting Events, and demoting any events that are at Never back to PossibleEvents.
        /// </summary>
        private void Clean()
        {
            //Since we'll be sorting the events, we'll add the promoted events while looking through PossibleEvents, and then sort at the end.
            //Since any event that is at Never can't be sorted, we'll move them out first.
            HashSet<Okazo<T>> DemotedEvents = [];
            for (int i = Events.Count - 1; i >= 0; i--)
            {
                if (Events[i].TimeRemaining.IsNever)
                {
                    DemotedEvents.Add(Events[i]);
                    Events.RemoveAt(i);
                }
            }
            //Before adding the demoted events, remove any not Never events from PossibleEvents and add them to Events
            foreach (Okazo<T> e in PossibleEvents.Where(x => !x.TimeRemaining.IsNever).ToList())
            {
                Events.Add(e);
                PossibleEvents.Remove(e);
            }
            //Sort the events now that we've added any promotable events to the main list
            Events.Sort();
            //Finally, add the Demoted Events back to PossibleEvents so we don't lose them.
            PossibleEvents.UnionWith(DemotedEvents);
        }
        #endregion

        #region helpers
        /// <summary>
        /// Used with any action that can only be performed during certain phases of the timeline to error check.
        /// </summary>
        /// <param name="validPhases">Any collection that can hold phases. Sets are probably fastest.</param>
        /// <exception cref="InvalidPhaseForActionException"></exception>
        protected void PhaseValid(ICollection<TimelinePhase> validPhases)
        {
            if (!validPhases.Contains(Phase))
            {
                throw new InvalidPhaseForActionException($"Phase must be one of {validPhases} to perform this action. Current phase: {Phase}");
            }
        }
        /// <summary>
        /// Changes the phase of the timeline for debugging purposes. This should only be used in unit tests.
        /// </summary>
        /// <param name="newPhase">The phase to set the timeline to. ALWAYS avoid using this if possible</param>
        /// <exception cref="InvalidOperationException">Always thrown. Catch in unit tests, but don't catch this ever in real code.</exception>
        public void DebugChangePhase(TimelinePhase newPhase)
        {
            Phase = newPhase;
            throw new InvalidOperationException("DebugChangePhase should only be used for testing purposes. Don't use this in production code.");
        }
        /// <summary>
        /// Gets what is subscribing to Advance. If you're not a unit test or debug menu, you probably shouldn't call this.
        /// </summary>
        /// <remarks>Does basic validation on the way. If these are tripped, something is bad</remarks>
        /// <returns>A list of objects </returns>
        /// <exception cref="InvalidOperationException">If you aren't subscribing with an IAdvanceable object or are subscribing with a static item, this is thrown.</exception>
        public IReadOnlyList<IAdvanceable<T>> GetAdvanceSubscribers()
        {
            if (Advance is null) return [];
            List<IAdvanceable<T>> ret= [];
            foreach (var item in Advance.GetInvocationList())
            {
                if (item.Target is null)
                {
                    throw new InvalidOperationException($"{item.Method} is a static method and should not be subscribed to Advance");
                }
                if(item.Target is not IAdvanceable<T> advanceableTarget)
                {
                    throw new InvalidOperationException($"{item.Target} is subscribing to Advance but doesn't implement {nameof(IAdvanceable<T>)}.");
                }
                if (item.Method.Name != nameof(IAdvanceable<T>.OnAdvance))
                {
                    System.Diagnostics.Debug.WriteLine($"{item.Target} has subscribed to Advance with the method {item.Method.Name}, not {nameof(IAdvanceable<T>.OnAdvance)}.");
                }
                ret.Add(advanceableTarget);
            }
            return ret;
        }
        /// <summary>
        /// Calls Rewire on every event in this timeline's Events and PossibleEvents.
        /// This is an orchestration helper, since Timeline 
        /// </summary>
        /// <param name="context">The context after cloning everything</param>
        public void RewireAllEvents(CloneContext context)
        {
            foreach (var e in Events) e.Rewire(context); //All events implement ICombatRewireable so we don't need to type cast and check.
            foreach (var e in PossibleEvents) e.Rewire(context);
        }
        #endregion
        #region Static Public Helper(s)
        //It is occasionally useful to simulate the functionality of a phase or phases without actually running that phase.
        //These methods help with that
        /// <summary>
        /// Simulates the events of the Purge phase on a list of events and set of possible events.
        /// Actually called by Purge, so behavior guarantied to be identical
        /// </summary>
        /// <remarks>Useful to use when displaying from the StepReport, to see what the clean timeline "would be"</remarks>
        /// <param name="events">List of events that should be considered the timeline</param>
        /// <param name="possibleEvents">Set of events to possibly add to events.</param>
        /// <returns>True if there's at least one event left in Events</returns>
        public static bool SimulatePurge(ref List<Okazo<T>> events, ref ISet<Okazo<T>> possibleEvents)
        {
            List<Okazo<T>> promotableEvents = [];
            List<Okazo<T>> purgeFromPossible = [];
            foreach (Okazo<T> e in possibleEvents)
            {
                if (e.CouldOccur && e.TimeRemaining.IsNever)
                {
                    // If the event could occur but is still at Never, keep it in possibleEvents and move on.
                    continue;
                }
                if (!e.TimeRemaining.IsNever)
                {
                    promotableEvents.Add(e);
                }
                //Remove everything except events that are (Never and CouldOccur)
                purgeFromPossible.Add(e);
            }
            foreach (Okazo<T> e in purgeFromPossible)
            {
                possibleEvents.Remove(e);
            }
            //Before adding the promotable events, remove any Never events from events (and put them in possibleEvents if possible)
            for (int i = events.Count - 1; i >= 0; i--)
            {
                if (events[i].TimeRemaining.IsNever)
                {
                    if (events[i].CouldOccur)
                    {
                        possibleEvents.Add(events[i]);
                    }
                    events.RemoveAt(i);
                }
            }
            //Finally, add any promotable events to events. Sorting will occur later
            events.AddRange(promotableEvents);
            return events.Count != 0;
        }
        #endregion
        #region Cloning
        /// <inheritdoc/>
        public object Clone(CloneContext context)
        {
            PhaseValid([TimelinePhase.Open]); //We shouldn't be cloning a timeline that is in the middle of processing events, since the point is making decisions and that only can happen in Open phase.
            if (context.TryGet(this, out Timeline<T> existing)) return existing;

            Timeline<T> clone = new();
            context.Register(this, clone);

            //Clone the events and possible events. It's okay if they're "in the wrong place" (like an event that is Never in Events here but ends up in PossibleEvents in the clone),
            //since during Purge and Sort, they'll be moved to the correct place.

            foreach (Okazo<T> okazo in Events)
            {
                Okazo<T> clonedOkazo = context.GetOrClone(okazo); //Okazo<T>s that might be relying on other properties outside the list of events will clone those things too. That is fine, since the context will make sure later that any attempts to clone again will short circuit
                clone.AddEvent(clonedOkazo); //Note that Never events will be added to PossibleEvents, which is fine since Purge would move them there anyway.
            }
            foreach (Okazo<T> okazo in PossibleEvents)
            {
                Okazo<T> clonedOkazo = context.GetOrClone(okazo);
                clone.AddPossibleEvent(clonedOkazo); //We might be adding a non-Never event to PossibleEvents, which is fine since Purge would move it to Events anyway.
            }

            //We don't clone InstantActionEvent since it is always Null when the timeline is in Open phase. Timelines also start Open and Not Terminated so we don't set those either.
            //the Advance event is subscribed to by the events themselves, so we don't clone that either.
            return clone;
        }
        #endregion
    }
    /// <summary>
    /// What state the timeline is in, which determines what happens when Update is called and what actions are allowed.
    /// </summary>
    public enum TimelinePhase
    {
        /// <summary>
        /// The timeline is open for events to be added and adjusted. Must be here before advancing time.
        /// </summary>
        Open,
        /// <summary>
        /// Any event that is not Never among Events and PossibleEvents is in Events, and all events in PossibleEvents are Never.
        /// </summary>
        Purged,
        /// <summary>
        /// All events in Events are sorted by time remaining.
        /// </summary>
        Sorted,
        /// <summary>
        /// The next event to occur is at time zero, and all events that are at time zero are at the front of the list in some deterministic order.
        /// </summary>
        Zeroed,
        /// <summary>
        /// An event has just occurred, either from the main list or as an instant action, but we haven't checked for any consequences of this event yet. This is where we check for any events that should occur immediately as a result of this event, and if there are any, we move to the InstantAction phase to do them before moving to Cleaning.
        /// </summary>
        PostEffect,
        /// <summary>
        /// Only reached if a Possible Event becomes 0 or negative during the PostEffect phase. Time is rewound so the earliest of these events is at time zero, and all events that are at time zero are at the front of the list in some deterministic order. Returns to PostEffect after this.
        /// </summary>
        InstantAction,
        /// <summary>
        /// After PostEffect and any InstantAction phases are complete, get the timeline ready for display. Sort out Events and PossibleEvents, and remove any events that are Never and can't occur. Goes to Display
        /// </summary>
        Cleaning,
        /// <summary>
        /// After Cleaning, the timeline is ready for display. A visual representation of the timeline should be generated at this point, and any events that are at time zero should be highlighted as occurring now. Set back to Open after this.
        /// </summary>
        Display,
        /// <summary>
        /// The battle is over, so the timeline is terminated. No events should be added or processed at this point, and the timeline should be displayed in its final state.
        /// </summary>
        Terminated = 255
    }
    /// <summary>
    /// Final results of the battle.
    /// </summary>
    public enum TerminationType
    {
        /// <summary>
        /// The timeline is not terminated
        /// </summary>
        NotTerminated,
        /// <summary>
        /// One of the sides escaped the battle
        /// </summary>
        Escape,
        /// <summary>
        /// The players won the battle
        /// </summary>
        Victory,
        /// <summary>
        /// If all players are knocked out
        /// </summary>
        DefeatedKO,
        /// <summary>
        /// If at least one player is killed, the battle is over, since, they're kids, they don't have the resilience to keep fighting after that.
        /// </summary>
        Killed,
        /// <summary>
        ///  If there are no events left to process, the battle is over. Very likely indicates a bug, since on a player turn, they should add at least one event to the timeline (a "give control back to player" event at minimum).
        /// </summary>
        NoEvents,
        /// <summary>
        /// Debug option. Should never be used in a real battle, but can be used for testing purposes when the battle ends without any of the other conditions being met, such as if the timeline is terminated manually or if there is a bug that causes the battle to end prematurely.
        /// </summary>
        UnknownEnding
    }
}
