using Combatants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace Combat
{
    /// <summary>
    /// Represents an action to take on a combat.
    /// </summary>
    /// <typeparam name="T">The numeric type used for the timeline inside</typeparam>
    /// <param name="CombatantUUID">The UUID of the combatant </param>
    public abstract record Action<T>(int CombatantUUID) where T : INumber<T>
    {
        /// <summary>
        /// Called by Combat to perform this action
        /// </summary>
        /// <param name="combat">What combat are we trying to do this action in?</param>
        /// <returns>True if the action happened, false otherwise</returns>
        /// <exception cref="InvalidActionException">Thrown if trying to perform this action is so wrong we shouldn't try</exception>
        public bool CommitAction(AbstractCombat<T> combat)
        {
            var combatant = TryGetCombatantByUUID(combat, CombatantUUID);
            if (!combatant.IsActive)
            {
                throw new InvalidActionException($"{combatant} is not active, so it can't take {this}");
            }
            if (OtherInvalidatingIssues(combat,combatant))
            {
                return false;
            }
            CommitValidatedAction(combat, combatant);
            return true;
        }
        /// <summary>
        /// Says whether this action could be taken in a combat right now, without taking it and without throwing.
        /// For anything that shows or picks among actions: a UI graying one out, or a commander leaving out what can't be done.
        /// </summary>
        /// <param name="combat">The combat (or a clone of it) to ask about</param>
        /// <returns>Null if the action can be taken. If it can't, the reason</returns>
        public string? WhyNotAllowed(AbstractCombat<T> combat)
        {
            if (!combat.ConvertToCombatant.TryGetValue(CombatantUUID, out Combatant<T>? combatant))
            {
                return $"there is no combatant in slot {CombatantUUID}";
            }
            if (!combatant.IsActive)
            {
                return "it isn't able to act";
            }
            return ReasonNotAllowed(combat, combatant);
        }
        /// <summary>
        /// Performs this action as a part of another action that holds it, at whatever moment that one decides: the actions a beat of an attack applies when it lands, say.
        /// Unlike CommitAction this doesn't ask whether the combatant is active. The action that holds this one has already decided its combatant can go through with it.
        /// Everything else is checked the same.
        /// </summary>
        /// <param name="combat">What combat are we trying to do this action in?</param>
        /// <returns>True if the action happened, false otherwise</returns>
        /// <exception cref="InvalidActionException">If there is no combatant in this action's slot</exception>
        public bool CommitAsPart(AbstractCombat<T> combat)
        {
            var combatant = TryGetCombatantByUUID(combat, CombatantUUID);
            if (OtherInvalidatingIssues(combat, combatant))
            {
                return false;
            }
            CommitValidatedAction(combat, combatant);
            return true;
        }
        /// <summary>
        /// Finds what the combatant should be. (might not need to be protected)
        /// </summary>
        /// <param name="combat"></param>
        /// <param name="UUID"></param>
        /// <returns></returns>
        /// <exception cref="InvalidActionException"></exception>
        protected Combatant<T> TryGetCombatantByUUID(AbstractCombat<T> combat,int UUID)
        {
            if (!combat.ConvertToCombatant.TryGetValue(UUID, out var combatant))
            {
                throw new InvalidActionException($"Combat {combat} doesn't have a combatant with UUID {UUID} " +
                                                 $"{this} is an invalid action.");
            }
            return combatant;
        }
        /// <summary>
        /// Override if there are other way for this action to be invalid to perform if the combatant exists and is active.
        /// </summary>
        /// <param name="combat">What combat are we trying to do this action in?</param>
        /// <param name="combatant">Which combatant are we?</param>
        /// <returns>True if we shouldn't do the action but it isn't worth throwing an exception</returns>
        /// <exception cref="InvalidActionException">If something is so dramatically wrong it should be an exception</exception>
        protected virtual bool OtherInvalidatingIssues(AbstractCombat<T> combat, Combatant<T> combatant){ return ReasonNotAllowed(combat, combatant) is not null; }
        /// <summary>
        /// Override to say why this action can't be taken by a combatant that exists and is active, when there is such a reason.
        /// This is what OtherInvalidatingIssues and WhyNotAllowed both ask, so the two always agree.
        /// </summary>
        /// <param name="combat">What combat are we trying to do this action in?</param>
        /// <param name="combatant">Which combatant are we?</param>
        /// <returns>Null if nothing stops it. Otherwise the reason, worded to follow "it can't, because"</returns>
        protected virtual string? ReasonNotAllowed(AbstractCombat<T> combat, Combatant<T> combatant) { return null; }
        /// <summary>
        /// This is the method that actually modifies the Combat to do the action
        /// </summary>
        /// <param name="combat">What combat are we trying to do this action in?</param>
        /// <param name="combatant">Which combatant are we?</param>
        protected abstract void CommitValidatedAction(AbstractCombat<T> combat, Combatant<T> combatant);
    }
}
