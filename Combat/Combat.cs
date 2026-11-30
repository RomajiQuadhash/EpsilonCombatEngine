using Combatants;
using CoreMetrics;
using System.Numerics;
using Timeline;
using Meters;
using Rationalz;

namespace Combat
{
    /// <summary>
    /// A combat with everything a BaseCombat leaves out: how a fight ends, each combatant's Choices, predictions, and what a UI needs to be told.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    /// <typeparam name="T">The numeric type used for the timeline</typeparam>
    public class Combat<T> : BaseCombat<T> where T : INumber<T>
    {
        /// <param name="rng">The RNG for everything in this combat that is down to luck</param>
        public Combat(ICombatRng rng) : base(rng)
        {
        }
        /// <summary>
        /// Constructor that sets nothing, for clones. Clone fills everything in.
        /// </summary>
        /// <param name="forClone">Not used. It is here to tell this constructor apart from the public one</param>
        protected Combat(bool forClone) : base(forClone)
        {
        }

        #region How the fight ends
        private FightEndWatch<T>? _lossWatch;
        private FightEndWatch<T>? _winWatch;
        /// <summary>
        /// True if player controlled combatants are allowed to escape. False unless it is set.
        /// </summary>
        public bool PlayersCanEscape { get; set; }
        /// <summary>
        /// True if combatants that aren't player controlled are allowed to escape. False unless it is set.
        /// </summary>
        public bool EnemiesCanEscape { get; set; }
        /// <summary>
        /// The combatants that are player controlled, in the order they were registered.
        /// </summary>
        public IEnumerable<Combatant<T>> Players => Combatants.Where(combatant => combatant.IsPlayerControlled);
        /// <summary>
        /// The combatants that aren't player controlled, in the order they were registered.
        /// </summary>
        public IEnumerable<Combatant<T>> Enemies => Combatants.Where(combatant => !combatant.IsPlayerControlled);
        /// <summary>
        /// Says whether the players have lost as things are right now, and how. The rules, in order:
        /// if a player is dead, the fight is lost (Killed). If not, and a player is bleeding, the fight stays open whatever else is true, since that bleed can still kill.
        /// If not, and every player is knocked out, the fight is lost (DefeatedKO).
        /// </summary>
        /// <returns>Killed or DefeatedKO if the fight is lost. Null if it isn't, which includes a combat with no players in it</returns>
        public TerminationType? LossDue()
        {
            bool anyPlayer = false;
            bool anyBleeding = false;
            bool allKnockedOut = true;
            foreach (Combatant<T> player in Players)
            {
                anyPlayer = true;
                if (player.IsDead)
                {
                    return TerminationType.Killed;
                }
                anyBleeding |= player.IsBleeding;
                allKnockedOut &= player.IsKOd;
            }
            if (!anyPlayer || anyBleeding || !allKnockedOut)
            {
                return null;
            }
            return TerminationType.DefeatedKO;
        }
        /// <summary>
        /// Says whether the players have won as things are right now. They have if they haven't lost, no player is bleeding,
        /// and every enemy is knocked out or dead. A revive that is still to come for an enemy doesn't hold the fight open.
        /// </summary>
        /// <returns>Victory if the fight is won. Null if it isn't, which includes a combat with no enemies in it</returns>
        public TerminationType? WinDue()
        {
            if (LossDue() is not null || Players.Any(player => player.IsBleeding))
            {
                return null;
            }
            bool anyEnemy = false;
            foreach (Combatant<T> enemy in Enemies)
            {
                anyEnemy = true;
                if (!enemy.IsKOd && !enemy.IsDead)
                {
                    return null;
                }
            }
            return anyEnemy ? TerminationType.Victory : null;
        }
        /// <summary>
        /// Puts the two events that watch for the fight ending on the timeline.
        /// </summary>
        protected override void OnStarting()
        {
            base.OnStarting();
            _lossWatch = new FightEndWatch<T>(this, true, Timeline);
            _winWatch = new FightEndWatch<T>(this, false, Timeline);
            AddToTimeline(_lossWatch);
            AddToTimeline(_winWatch);
        }
        /// <summary>
        /// Makes a card that ends the fight when it occurs, with this combat listening to it. For an escape, or for an ending a game decides by itself.
        /// </summary>
        /// <remarks>Like other events, it isn't put on the timeline. Use AddToTimeline once it is made.</remarks>
        /// <param name="reason">How the fight ends: Victory, DefeatedKO, Killed, Escape or UnknownEnding</param>
        /// <param name="timeToEvent">How long from now until it ends</param>
        /// <param name="escaperSlot">The slot of a combatant that has to still be able to act when the card occurs, or the fight carries on. Null for nobody</param>
        /// <exception cref="ArgumentException">If reason is NotTerminated or NoEvents</exception>
        public FightEndCard<T> CreateFightEndCard(TerminationType reason, T timeToEvent, int? escaperSlot = null)
        {
            FightEndCard<T> card = new(reason, timeToEvent, escaperSlot, Timeline);
            card.Occurring += OnFightEndCard;
            return card;
        }
        /// <summary>
        /// A card that ends the fight is occurring. The fight ends, unless the card is for someone escaping who can no longer act.
        /// </summary>
        private void OnFightEndCard(object _, Okazo<T> okazo)
        {
            if (okazo is not FightEndCard<T> card)
            {
                return;
            }
            if (card.EscaperSlot is int slot && (!ConvertToCombatant.TryGetValue(slot, out Combatant<T>? escaper) || !escaper.IsActive))
            {
                return;
            }
            Timeline.Terminate(card.Reason);
        }
        /// <summary>
        /// True if a combatant is on a side that is allowed to escape: PlayersCanEscape for one that is player controlled, EnemiesCanEscape for one that isn't.
        /// </summary>
        public bool CanEscape(Combatant<T> combatant)
        {
            return combatant.IsPlayerControlled ? PlayersCanEscape : EnemiesCanEscape;
        }
        #endregion
        #region Cloning
        protected override BaseCombat<T> CreateEmptyForClone(CloneContext context)
        {
            return new Combat<T>(true);
        }
        protected override void CopyPropertiesForClone(BaseCombat<T> clone, CloneContext context)
        {
            base.CopyPropertiesForClone(clone, context);
            if (clone is not Combat<T> combatClone)
            {
                throw new UnrecoverableCloneException("Somehow, we cloned a Combat and got a different type back. This should never happen.");
            }
            combatClone.PlayersCanEscape = PlayersCanEscape;
            combatClone.EnemiesCanEscape = EnemiesCanEscape;
            combatClone._lossWatch = _lossWatch is null ? null : context.GetOrClone(_lossWatch);
            combatClone._winWatch = _winWatch is null ? null : context.GetOrClone(_winWatch);
        }
        #endregion
    }
}
