using Combat;
using Combatants;
using System.Numerics;

namespace ScenarioLoading
{
    /// <summary>Loads a scenario combat and adds its configured combatants using a host-supplied PLAYER commander.</summary>
    /// <remarks>copilot written, romaji approved</remarks>
    public sealed class ScenarioCombat<T> where T : INumber<T>
    {
        private bool _combatantsAdded;
        /// <summary>
        /// The Combat this makes
        /// </summary>
        public Combat<T> Combat { get; }
        /// <summary>
        /// The config file loaded from
        /// </summary>
        public CombatConfig Config { get; }
        /// <summary>
        /// Makes a combat of the scenario from the fight path of the Scenario and what seed to run on
        /// </summary>
        /// <param name="scenario"></param>
        /// <param name="seed"></param>
        public ScenarioCombat(Scenario scenario, ulong seed)
        {
            Config = CombatConfig.Load(scenario.FightPath);
            Combat = new Combat<T>(new SeededCombatRng(seed)) { PlayersCanEscape = true };
        }
        /// <summary>
        /// Adds the combatants with their commanders.
        /// </summary>
        /// <param name="playerCommander">What commander players should have.</param>
        /// <exception cref="InvalidOperationException">If we've already added the combatants</exception>
        /// <exception cref="ArgumentNullException">If there are players but no Player commander</exception>
        public void AddCombatants(AbstractCommander<T, Combatant<T>>? playerCommander = null)
        {
            if (_combatantsAdded)
            {
                throw new InvalidOperationException("Combatants have already been added to this combat");
            }

            bool hasPlayer = Config.Combatants.Keys.Any(name => Config.AiNameOf(name) == CombatConfig.PlayerAiName);
            if (hasPlayer && playerCommander is null)
            {
                throw new ArgumentNullException(nameof(playerCommander), "The host must supply a commander for PLAYER combatants");
            }

            Dictionary<string, AbstractCommander<T, Combatant<T>>> commanders = Config.Combatants.Keys
                .Select(Config.AiNameOf)
                .Where(name => name is not (CombatConfig.NullAiName or CombatConfig.PlayerAiName))
                .Distinct()
                .ToDictionary(name => name, name => Config.CreateCommander<T>(name));
            if (playerCommander is not null)
            {
                commanders.Add(CombatConfig.PlayerAiName, playerCommander);
            }

            int slot = 1;
            foreach (CombatantDefinition definition in Config.Combatants.Values)
            {
                Config.AddWithCommander(Combat, definition.Name, slot++, commanders);
            }
            _combatantsAdded = true;
        }
    }
}
