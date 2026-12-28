using System.Numerics;
using CoreMetrics;
using Meters;
using Rationalz;
using Timeline;

namespace Combatants
{
    /// <summary>
    /// Abstract theoretical class for a combatant (player or AI) in a combat. Holds all the stats, none of the decision making 
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public abstract class AbstractCombatant<T> : ICombatCloneable where T : INumber<T> 
    {
        /// <summary>
        /// The timeline that this combatant is a part of.
        /// Should be set when the combatant is created, and should not be changed after that.
        /// </summary>
        public required Timeline<T> OwningTimeline { get; set; }
        /// <summary>
        /// What the combatant's health is. Also includes the combatant's max and min health (min only not zero if the combatant is bleeding).
        /// </summary>
        /// <remarks>Should be a type designed to take changes over time well.</remarks>
        public abstract HealthMeter<T> HealthMeter { get; }
        /// <summary>
        /// Shared across all combatants in a combat, holds who has the next turn
        /// A combatant's turn card puts that combatant here when it occurs. Whatever runs the turn clears it when the turn is over.
        /// </summary>
        public abstract CurrentTurnHolder<AbstractCombatant<T>> TurnHolder { get; init; }
        /// <inheritdoc/>
        public abstract object Clone(CloneContext context);

        /// <summary>
        /// How to tell this combatant apart from others and trace this back to the original from a clone.
        /// </summary>
        public int UUID { get; set; } = Guid.NewGuid().GetHashCode();

        #region Status Flags
        //These should be used for universal status flags, like "is dead", "is KO'd", "can be killed", etc.
        //Other flags should likely use some kind of set or dictionary for more flexibility, extensibility, and keeping core ideas separate from more specific ideas.
        //These should all be "computed" properties, to avoid any illegal states (like being active and dead at the same time).

        /// <summary>
        /// Can this combatant take actions?
        /// </summary>
        /// <remarks>Likely similar to TurnCard is not null, but there might be cases where they're different</remarks>
        public abstract bool IsActive { get; }
        /// <summary>
        /// True if a player decides what this combatant does, false if something else does.
        /// Wherever the timeline has one priority for players and another for everyone else (knock out, death, bleeding, getting control back), this picks between them.
        /// </summary>
        public abstract bool IsPlayerControlled { get; init; }
        /// <summary>
        /// Might be per enemy or battle generally (like a human enemy combatant not killable but the aliens are)
        /// </summary>
        public abstract bool CanBeKilled { get; set; }
        /// <summary>
        /// If the combatant is dead. If this is a player, this will be a game over condition
        /// </summary>
        public abstract bool IsDead { get; }
        /// <summary>
        /// Is the combatant in a state where they can go to negative health and die? Note that if a combatant is bleeding,
        /// they remain active past 0 HP but will be KO'd if they stop below 0 or die if they reach their negative health limit.
        /// </summary>
        /// <remarks>This should likely be tied to if the minimum of the HealthMeter is negative, rather than being directly set.
        /// However, I could imagine setting this to trigger a change in the HealthMeter</remarks>
        public abstract bool IsBleeding { get; }
        /// <summary>
        /// HP at 0 and not bleeding or was KO'd when bleeding started?
        /// Cleared if the combatant is healed above 0 or if they die.
        /// </summary>
        /// <remarks>Will need slightly more logic than just "HP&lt;=0?". Be careful using HP&lt;=0.</remarks>
        public abstract bool IsKOd { get; }
        /// <summary>
        /// Is the combatant unable to act but not dead or KO'd? Check specific flags for more details
        /// </summary>
        public abstract bool IsOtherwiseIncapacitated { get; }
        #endregion
        #region Generic Allowed Properties
        //These are collections of properties that may or may not be needed stored in a standard way

        /// <summary>
        /// What status effects are applying to this combatant, and for each one, which combatant owns it (the one that put it there, or took it over).
        /// The owner is null for an effect that nobody owns, such as one from the battle itself.
        /// Note that they don't have durations, those are set by events adding and removing them
        /// </summary>
        /// <remarks>
        /// A combatant has each status effect at most once, which is why this is keyed by the effect: one that is already here can't be added again.
        /// Taking an effect over means changing its owner, not adding a second one.
        /// </remarks>
        public abstract IDictionary<StatusEffects, AbstractCombatant<T>?> StatusEffects { get; set; }
        /// <summary>
        /// Additional elements represented by meters that others might look to modify
        /// </summary>
        public abstract IDictionary<MeterTypes,IMeter<T>> AdditionalMeters { get; set; }
        /// <summary>
        /// Stores the stats including their modifications. Speed is in here too, as the same meter that the Speed property gives,
        /// so that changing or showing "a stat" never has to treat Speed as a special case.
        /// </summary>
        /// <remarks>
        /// Use this to change or show a stat. For anything about timing, use the Speed property:
        /// here Speed is only a stat meter, whose value is the raw speed, and delays must come from the speed fraction and never the raw speed.
        /// </remarks>
        public abstract IDictionary<CombatStats,StatModificationMeter<T>> ChangeableStats {  get; set; }
        #endregion

        #region Pace, Speed, and Turns
        //"Pace" is the imagined amount of real time each Delta takes. The pace gets faster if the fastest combatant gets faster
        //Speed is a specific property used in relation to other combatants' speeds to determine when they can act.
        //Turns are when a combatant can make a decision about what to do next and is loosely based on their speed but also,
        //what actions they last took.

        /// <summary>
        /// Represents when the combatant's next turn will occur.
        /// May be updated if the combatant is waiting for something to happen and this is the longest they will wait before giving up.
        /// Will be null if the combatant isn't active but the converse isn't true (it will be null if 
        /// </summary>
        /// <remarks>You will likely want to make a more type specific version and override this property to return that one.</remarks>
        public abstract AbstractTurnCard<T, AbstractCombatant<T>>? TurnCard { get; set; }
        /// <summary>
        /// How fast the combatant is. Note that not all elements of the events this combatant takes will be based on Speed,
        /// but higher Speed should generally reduce the time spent waiting between taking meaningful actions (windup, recovery, etc.).
        /// Speed is only relative to other combatants' speeds, so if you get faster and you're already the fastest,
        /// it will slow others down rather than make you faster.
        /// </summary>
        public abstract SpeedMeter<T> Speed { get; }
        //Since delays are set at the start of the delay, no need for any structures to dynamically adjust delays 
        #endregion
        #region Deligates Handler
        /// <summary>
        /// Default handler for events that involve this combatant. 
        /// If an event is created not by this combatant that involves this combatant, it will subscribe it to this handler, so ensure this has cases for that.
        /// </summary>
        /// <param name="_">Ignored source of the Occur event (since the second parameter is the same but typed)</param>
        /// <param name="okazo">The Okazo that this combatant needs to be made aware of</param>
        public abstract void OnOccur(object _,Okazo<T> okazo);
        /// <summary>
        /// Should be used for events that this combatant makes for itself.
        /// Event handler
        /// </summary>
        /// <param name="_">Ignored source of the Occur event (since the second parameter is the same but typed)</param>
        /// <param name="okazo">The Okazo that this combatant needs to be made aware of</param>
        protected abstract void OnOccurSelf(object _, Okazo<T> okazo);
        #endregion
    }
}
