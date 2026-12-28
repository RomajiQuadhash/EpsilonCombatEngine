using Combatants;
using Meters;
using Rationalz;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Timeline;

namespace Combat
{
    /// <summary>
    /// Choices, combatants and AI settings read from JSON, so that a game can keep them in a file and not in code.
    /// The file can have // comments and trailing commas. An exact number can be written as a whole number, a decimal, or a fraction in a string ("7/10").
    /// The numbers that tune the engine itself are not here. Those are in BattleTuning.
    /// </summary>
    /// <remarks>
    /// The shape of the file:
    /// { "choices": [ ... ], "combatants": [ ... ], "ai": { "name": { ... } } }
    /// A choice: name, kind (Attack, Wait or Escape), targets, targetState, bias, windup, ownTime, delayAfter, accuracy, directBonus, isAnim, missAnimation, missAnimationTime,
    /// costs [ { meter, amount } ], requirements [ { meter, min, max } ], beats [ { offset, rollsToHit, onUser, effects [ { type, ... } ] } ].
    /// An effect's type is the name of its record (DamageOverTime, Bleed, InstantDamage, InstantHeal, HealOverTime, ChangeStat, ApplyStatus, Revive, ChangeMeter)
    /// and its other properties are that record's, starting with a small letter.
    /// A combatant: name, player, canBeKilled, health, speed, defense, guard, attack, precision, evasion, minRatio, maxRatio,
    /// mp and charge { initial, max, gain, every }, progression { initial, max }, vibe, choices [ names ], ai, firstTurnDelay, deathWins.
    /// firstTurnDelay is how long it waits for its first turn in place of BattleTuning.FirstTurnDelay, stretched by its speed the same way,
    /// so that combatants with the same speed don't all start at the same moment. 
    /// deathWins: true means the players win the moment it dies.
    /// Everything but a name has a default.
    /// A combatant's ai says what decides for it: a name from "ai" for a commander that scores with those settings, "PLAYER" for one that asks a player,
    /// or "RANDOM" for one that picks at random, or "NULL" for no commander from this file: it takes no turns,
    /// or whoever adds it gives it a commander the file knows nothing about (a ListCommander, or one a game wrote).
    /// Combatants that say the same share one commander, so a fight has one for its players
    /// and one for each way its enemies decide, however many combatants there are.
    /// AI settings: victoryValue, decayScale, koReward, downPenalty, selfPenalty, preservation, temperature, candidateLimit, hardLine.
    /// The set called "DEFAULT" is what every other set starts from, so a named set only says what it changes, and it is what a combatant that names none gets.
    /// What "DEFAULT" itself leaves out, or a file with no "DEFAULT", comes from AiSettings.
    /// Claude written, Romaji approved after some changes
    /// </remarks>
    /// <remarks>
    /// Holds all the AI settings, choices, and combatants to make
    /// </remarks>
    /// <param name="choices">Dictionary of Name to choices</param>
    /// <param name="combatants">Dictionary of combatant name to Combatant definitions</param>
    /// <param name="ai">What AI exist, keyed by their name</param>
    /// <param name="defaultAi">What the un-specified AI should be </param>
    public sealed class CombatConfig(Dictionary<string, Choice> choices, Dictionary<string, CombatantDefinition> combatants, Dictionary<string, AiSettings> ai, AiSettings defaultAi)
    {
        /// <summary>
        /// Every Choice in the file, by name.
        /// </summary>
        public IReadOnlyDictionary<string, Choice> Choices { get; } = choices;
        /// <summary>
        /// Every combatant in the file, by name.
        /// </summary>
        public IReadOnlyDictionary<string, CombatantDefinition> Combatants { get; } = combatants;
        /// <summary>
        /// Every set of AI settings in the file, by name, each already filled in from the default. The default itself is not among them.
        /// </summary>
        public IReadOnlyDictionary<string, AiSettings> Ai { get; } = ai;
        /// <summary>
        /// The AI settings a combatant gets when it names none: the file's set called "DEFAULT", or AiSettings' own values if the file has none.
        /// </summary>
        public AiSettings DefaultAi { get; } = defaultAi;
        /// <summary>
        /// The name of the set of AI settings that the others start from. It has to be written exactly like this, in capitals, so that it can be looked up by name.
        /// </summary>
        public const string DefaultAiName = "DEFAULT";
        /// <summary>
        /// What a combatant's ai says when a player decides for it. It is not a set of AI settings, and no set can be called this.
        /// </summary>
        public const string PlayerAiName = "PLAYER";
        /// <summary>
        /// What a combatant's ai says when it picks at random. It is not a set of AI settings, and no set can be called this.
        /// </summary>
        public const string RandomAiName = "RANDOM";
        /// <summary>
        /// What a combatant's ai says when the config gives it no commander. With AddWithCommander it then has none and takes no turns.
        /// It is also what to say for a combatant whose commander isn't something this file can describe: add that one with AddTo and the commander.
        /// It is not a set of AI settings, and no set can be called this.
        /// </summary>
        public const string NullAiName = "NULL";

        /// <summary>
        /// What decides for a combatant in this config, as its ai says it: PLAYER, RANDOM, NULL, DEFAULT, or the name of a set of AI settings.
        /// Combatants with the same answer can share one commander.
        /// </summary>
        /// <exception cref="ArgumentException">If there is no combatant by that name in this config</exception>
        public string AiNameOf(string combatantName)
        {
            if (!Combatants.TryGetValue(combatantName, out CombatantDefinition? definition))
            {
                throw new ArgumentException($"There is no combatant called {combatantName} in this config", nameof(combatantName));
            }
            return definition.Ai ?? DefaultAiName;
        }
        /// <summary>
        /// Makes the commander that an ai name stands for: a PlayerCommander for PLAYER, a RandomCommander for RANDOM,
        /// and for anything else a ScoringCommander with the settings of that name (DEFAULT included).
        /// Each call makes a new one, so to have combatants share a commander make it once and hand the same one to each,
        /// which is what CreateCommanders and AddWithCommander do between them.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="aiName">PLAYER, RANDOM, DEFAULT, or the name of a set of AI settings in this config</param>
        /// <param name="playerInput">What a PlayerCommander asks the player through. Only needed for PLAYER</param>
        /// <exception cref="ArgumentException">If there are no AI settings by that name in this config (NULL included, which stands for no commander), or it is PLAYER and there is nothing to ask through</exception>
        public AbstractCommander<T, Combatant<T>> CreateCommander<T>(string aiName, IPlayerInput<T>? playerInput = null) where T : INumber<T>
        {
            switch (aiName)
            {
                case PlayerAiName:
                    return new PlayerCommander<T>(playerInput ?? throw new ArgumentException("A player's commander was given nothing to ask the player through", nameof(playerInput)));
                case RandomAiName:
                    return new RandomCommander<T>();
                case DefaultAiName:
                    return new ScoringCommander<T>(DefaultAi);
                case NullAiName:
                    throw new ArgumentException($"{NullAiName} stands for no commander from the config, so there is none to make", nameof(aiName));
                default:
                    if (!Ai.TryGetValue(aiName, out AiSettings? settings))
                    {
                        throw new ArgumentException($"There are no AI settings called {aiName} in this config", nameof(aiName));
                    }
                    return new ScoringCommander<T>(settings);
            }
        }
        /// <summary>
        /// Makes one commander for each different ai the combatants in this config have, by that ai's name. There is none for NULL.
        /// Hand the result to AddWithCommander and combatants with the same ai share a commander.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="playerInput">What a PlayerCommander asks the player through. Only needed if a combatant's ai is PLAYER</param>
        /// <exception cref="ArgumentException">If a combatant's ai is PLAYER and there is nothing to ask through</exception>
        public Dictionary<string, AbstractCommander<T, Combatant<T>>> CreateCommanders<T>(IPlayerInput<T>? playerInput = null) where T : INumber<T>
        {
            return Combatants.Keys.Select(AiNameOf).Where(name => name != NullAiName).Distinct().ToDictionary(name => name, name => CreateCommander(name, playerInput));
        }
        /// <summary>
        /// Reads a config from a file.
        /// </summary>
        /// <exception cref="FormatException">If something in the file can't be understood. The message says what and where</exception>
        public static CombatConfig Load(string path)
        {
            return Parse(File.ReadAllText(path));
        }
        /// <summary>
        /// Reads a config from JSON text.
        /// </summary>
        /// <exception cref="FormatException">If something in the text can't be understood. The message says what and where</exception>
        public static CombatConfig Parse(string json)
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            }
            catch (JsonException e)
            {
                throw new FormatException($"The config isn't valid JSON: {e.Message}", e);
            }
            using (document)
            {
                JsonElement root = document.RootElement;
                Dictionary<string, Choice> choices = [];
                foreach (JsonElement element in List(root, "choices"))
                {
                    Choice choice = ReadChoice(element);
                    if (!choices.TryAdd(choice.Name, choice))
                    {
                        throw new FormatException($"There are two choices called {choice.Name}");
                    }
                }
                Dictionary<string, AiSettings> ai = [];
                AiSettings defaultAi = new();
                if (root.TryGetProperty("ai", out JsonElement aiElement))
                {
                    //The default is read first, wherever it is in the file, since every other set starts from it
                    if (aiElement.TryGetProperty(DefaultAiName, out JsonElement defaultElement))
                    {
                        defaultAi = ReadAi(defaultElement, defaultAi);
                    }
                    foreach (JsonProperty settings in aiElement.EnumerateObject())
                    {
                        if (settings.Name is PlayerAiName or RandomAiName or NullAiName)
                        {
                            throw new FormatException($"A set of AI settings can't be called {settings.Name}, which is what a combatant says to have no AI settings at all");
                        }
                        if (settings.Name != DefaultAiName)
                        {
                            ai[settings.Name] = ReadAi(settings.Value, defaultAi);
                        }
                    }
                }
                Dictionary<string, CombatantDefinition> combatants = [];
                foreach (JsonElement element in List(root, "combatants"))
                {
                    CombatantDefinition combatant = ReadCombatant(element);
                    foreach (string choice in combatant.Choices)
                    {
                        if (!choices.ContainsKey(choice))
                        {
                            throw new FormatException($"{combatant.Name} has a choice called {choice}, and there is no such choice");
                        }
                    }
                    if (combatant.Ai is not null && combatant.Ai is not (DefaultAiName or PlayerAiName or RandomAiName or NullAiName) && !ai.ContainsKey(combatant.Ai))
                    {
                        throw new FormatException($"{combatant.Name} uses AI settings called {combatant.Ai}, and there are none by that name");
                    }
                    if (!combatants.TryAdd(combatant.Name, combatant))
                    {
                        throw new FormatException($"There are two combatants called {combatant.Name}");
                    }
                }
                return new CombatConfig(choices, combatants, ai, defaultAi);
            }
        }
        /// <summary>
        /// Makes a combatant from its definition, puts it in a combat in a slot, gives it its name, and gives its commander its Choices.
        /// Its own first turn delay and whether its death wins the fight are set on the combat for that slot, if the definition has them.
        /// Only a ChoiceCommander holds Choices. With any other commander, or none, ChoicesOf says what they are for whatever does hold them.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="combat">The combat to add it to</param>
        /// <param name="combatantName">The name of the combatant in this config</param>
        /// <param name="slot">The slot to put it in, which becomes its UUID</param>
        /// <param name="commander">Who decides what it does. Null for nobody, in which case it takes no turns</param>
        /// <returns>The combatant, or null if the combat was already at its enemy cap</returns>
        /// <exception cref="ArgumentException">If there is no combatant by that name in this config, or the slot is already taken. Nothing is changed in either case</exception>
        public Combatant<T>? AddTo<T>(Combat<T> combat, string combatantName, int slot, AbstractCommander<T, Combatant<T>>? commander) where T : INumber<T>
        {
            if (!Combatants.TryGetValue(combatantName, out CombatantDefinition? definition))
            {
                throw new ArgumentException($"There is no combatant called {combatantName} in this config", nameof(combatantName));
            }
            //Checked before the combatant is made and not left to registering, since making it puts its meters on the timeline and its speed among the others
            if (combat.ConvertToCombatant.ContainsKey(slot))
            {
                throw new ArgumentException($"There is already a combatant in slot {slot}", nameof(slot));
            }
            Combatant<T> combatant = definition.Build(combat, slot);
            if (!combat.TryRegisterNewCombatant(combatant, commander))
            {
                combatant.Leave();
                return null;
            }
            combat.SetName(slot, definition.Name);
            if (definition.FirstTurnDelay is Rational<long> firstTurnDelay)
            {
                combat.SetFirstTurnDelay(slot, AttackWorking.ToTime<T>(firstTurnDelay));
            }
            if (definition.DeathWins)
            {
                combat.SetDeathWins(slot);
            }
            if (commander is ChoiceCommander<T> holdsChoices)
            {
                holdsChoices.SetChoices(slot, ChoicesOf(combatantName));
            }
            return combatant;
        }
        /// <summary>
        /// The same as AddTo, with the commander for the combatant's ai (see AiNameOf), taken from commanders that were already made (by CreateCommanders, say).
        /// Combatants with the same ai are handed the same one. One whose ai is NULL is added with no commander, and takes no turns.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="combat">The combat to add it to</param>
        /// <param name="combatantName">The name of the combatant in this config</param>
        /// <param name="slot">The slot to put it in, which becomes its UUID</param>
        /// <param name="commanders">The commanders to pick from, by ai name</param>
        /// <returns>The combatant, or null if the combat was already at its enemy cap</returns>
        /// <exception cref="ArgumentException">
        /// If there is no combatant by that name in this config, there is no commander for its ai among those given, or the slot is already taken.
        /// Nothing is changed in any of those cases
        /// </exception>
        public Combatant<T>? AddWithCommander<T>(Combat<T> combat, string combatantName, int slot, IReadOnlyDictionary<string, AbstractCommander<T, Combatant<T>>> commanders)
            where T : INumber<T>
        {
            string aiName = AiNameOf(combatantName);
            AbstractCommander<T, Combatant<T>>? commander = null;
            if (aiName != NullAiName && !commanders.TryGetValue(aiName, out commander))
            {
                throw new ArgumentException($"{combatantName} is decided for by {aiName}, and there is no commander for that among those given", nameof(commanders));
            }
            return AddTo(combat, combatantName, slot, commander);
        }
        /// <summary>
        /// The Choices a combatant in this config has, in the order its definition lists them.
        /// </summary>
        /// <exception cref="ArgumentException">If there is no combatant by that name in this config</exception>
        public IReadOnlyList<Choice> ChoicesOf(string combatantName)
        {
            if (!Combatants.TryGetValue(combatantName, out CombatantDefinition? definition))
            {
                throw new ArgumentException($"There is no combatant called {combatantName} in this config", nameof(combatantName));
            }
            return definition.Choices.Select(name => Choices[name]).ToList();
        }

        #region Reading
        private static IEnumerable<JsonElement> List(JsonElement parent, string name)
        {
            return parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out JsonElement list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];
        }
        private static string Text(JsonElement parent, string name, string? fallback = null)
        {
            if (parent.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString()!;
            }
            return fallback ?? throw new FormatException($"Something in the config has no \"{name}\": {Shortened(parent)}");
        }
        private static string Shortened(JsonElement element)
        {
            string text = element.GetRawText();
            return text.Length > 120 ? text[..120] + "..." : text;
        }
        private static bool Flag(JsonElement parent, string name, bool fallback)
        {
            return parent.TryGetProperty(name, out JsonElement value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : fallback;
        }
        private static int Whole(JsonElement parent, string name, int fallback)
        {
            return WholeOrNull(parent, name) ?? fallback;
        }
        private static int? WholeOrNull(JsonElement parent, string name)
        {
            if (!parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int whole))
            {
                return whole;
            }
            throw new FormatException($"\"{name}\" has to be a whole number, and is {value.GetRawText()}");
        }
        private static double Floating(JsonElement parent, string name, double fallback)
        {
            return FloatingOrNull(parent, name) ?? fallback;
        }
        private static double? FloatingOrNull(JsonElement parent, string name)
        {
            if (!parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }
            if (value.ValueKind == JsonValueKind.Number)
            {
                return value.GetDouble();
            }
            throw new FormatException($"\"{name}\" has to be a number, and is {value.GetRawText()}");
        }
        private static Rational<long> Exact(JsonElement parent, string name, Rational<long> fallback)
        {
            return ExactOrNull(parent, name) ?? fallback;
        }
        /// <summary>
        /// An exact number: a whole number, a decimal, or a string holding either of those or a fraction such as "7/10".
        /// </summary>
        private static Rational<long>? ExactOrNull(JsonElement parent, string name)
        {
            if (!parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }
            string text = value.ValueKind switch
            {
                JsonValueKind.Number => value.GetRawText(),
                JsonValueKind.String => value.GetString()!,
                _ => throw new FormatException($"\"{name}\" has to be a number or a fraction in a string, and is {value.GetRawText()}"),
            };
            return ParseExact(text) ?? throw new FormatException($"\"{name}\" has to be a number or a fraction such as \"7/10\", and is {value.GetRawText()}");
        }
        /// <summary>
        /// Turns "3", "-0.25" or "7/10" into an exact fraction. Null if the text is none of those.
        /// </summary>
        public static Rational<long>? ParseExact(string text)
        {
            string[] parts = text.Split('/');
            if (parts.Length == 2)
            {
                return ParseExact(parts[0]) is Rational<long> top && ParseExact(parts[1]) is Rational<long> bottom && bottom.Numerator != 0 ? top / bottom : null;
            }
            if (parts.Length != 1 || !decimal.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number))
            {
                return null;
            }
            long bottomOfDecimal = 1;
            while (number != decimal.Truncate(number) && bottomOfDecimal < 1_000_000_000_000)
            {
                number *= 10;
                bottomOfDecimal *= 10;
            }
            return new Rational<long>((long)number, bottomOfDecimal);
        }
        private static E Named<E>(JsonElement parent, string name, E fallback) where E : struct, Enum
        {
            if (!parent.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            {
                return fallback;
            }
            if (value.ValueKind == JsonValueKind.String && Enum.TryParse(value.GetString(), true, out E named))
            {
                return named;
            }
            throw new FormatException($"\"{name}\" has to be one of {string.Join(", ", Enum.GetNames<E>())}, and is {value.GetRawText()}");
        }
        private static E Named<E>(JsonElement parent, string name) where E : struct, Enum
        {
            if (!parent.TryGetProperty(name, out _))
            {
                throw new FormatException($"Something in the config has no \"{name}\": {Shortened(parent)}");
            }
            return Named<E>(parent, name, default);
        }
        private static Choice ReadChoice(JsonElement element)
        {
            string name = Text(element, "name");
            List<Beat> beats = [];
            foreach (JsonElement beat in List(element, "beats"))
            {
                beats.Add(new Beat(Exact(beat, "offset", Rational<long>.Zero), [.. List(beat, "effects").Select(ReadEffect)], Flag(beat, "rollsToHit", true), Flag(beat, "onUser", false)));
            }
            List<MeterCost> costs = [.. List(element, "costs").Select(cost => new MeterCost(Named<MeterTypes>(cost, "meter"), Whole(cost, "amount", 0)))];
            List<MeterRange> requirements = [.. List(element, "requirements").Select(range => new MeterRange(Named<MeterTypes>(range, "meter"), ExactOrNull(range, "min"), ExactOrNull(range, "max")))];
            AttackParameters parameters = new(name, Exact(element, "windup", Rational<long>.Zero), Exact(element, "ownTime", Rational<long>.Zero), Exact(element, "delayAfter", Rational<long>.Zero),
                Exact(element, "accuracy", Rational<long>.One), beats, ExactOrNull(element, "directBonus"), Flag(element, "isAnim", true),
                costs.Count > 0 ? costs : null, requirements.Count > 0 ? requirements : null,
                element.TryGetProperty("missAnimation", out JsonElement miss) && miss.ValueKind == JsonValueKind.String ? miss.GetString() : null, ExactOrNull(element, "missAnimationTime"));
            return new Choice(name, Named(element, "kind", ChoiceKind.Attack), Named(element, "targets", TargetKind.OneOpponent), parameters,
                Named(element, "targetState", TargetState.Up), Exact(element, "bias", Rational<long>.Zero));
        }
        private static Effect ReadEffect(JsonElement element)
        {
            string type = Text(element, "type");
            Rational<long> zero = Rational<long>.Zero;
            return type.ToLowerInvariant() switch
            {
                "damageovertime" => new DamageOverTime(Exact(element, "power", zero), Exact(element, "duration", zero), Whole(element, "ticks", 1)),
                "bleed" => new Bleed(Exact(element, "power", zero), Exact(element, "duration", zero), Whole(element, "ticks", 1)),
                "instantdamage" => new InstantDamage(Exact(element, "power", zero)),
                "instantheal" => new InstantHeal(Whole(element, "amount", 0)),
                "healovertime" => new HealOverTime(Whole(element, "amount", 0), Exact(element, "duration", zero), Whole(element, "ticks", 1)),
                "changestat" => new ChangeStat(Named<CombatStats>(element, "stat"), Exact(element, "ratioChange", zero), Exact(element, "duration", zero),
                    Flag(element, "endsWhenUserDown", false), ExactOrNull(element, "chance")),
                "applystatus" => new ApplyStatus(Named<StatusEffects>(element, "status"), Exact(element, "duration", zero), Flag(element, "endsWhenUserDown", false), ExactOrNull(element, "chance")),
                "revive" => new Revive(Whole(element, "health", 1)),
                "changemeter" => new ChangeMeter(Named<MeterTypes>(element, "meter"), Exact(element, "amount", zero)),
                _ => throw new FormatException($"There is no kind of effect called {type}"),
            };
        }
        /// <summary>
        /// Reads one set of AI settings. Whatever it doesn't say is taken from the set it starts from.
        /// A hard line is the one setting that can be nothing, so a set turns off a hard line it would have started with by saying "hardLine": null.
        /// </summary>
        private static AiSettings ReadAi(JsonElement element, AiSettings defaults)
        {
            return new AiSettings(Floating(element, "victoryValue", defaults.VictoryValue), Floating(element, "decayScale", defaults.DecayScale), Floating(element, "koReward", defaults.KoReward),
                Floating(element, "downPenalty", defaults.DownPenalty), Floating(element, "selfPenalty", defaults.SelfPenalty), Floating(element, "preservation", defaults.Preservation),
                Floating(element, "temperature", defaults.Temperature), Whole(element, "candidateLimit", defaults.CandidateLimit),
                element.TryGetProperty("hardLine", out _) ? FloatingOrNull(element, "hardLine") : defaults.HardLine);
        }
        private static RisingMeterDefinition? ReadRisingMeter(JsonElement parent, string name)
        {
            if (!parent.TryGetProperty(name, out JsonElement element) || element.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            return new RisingMeterDefinition(Whole(element, "initial", 0), Whole(element, "max", 0), Whole(element, "gain", 0), Exact(element, "every", Rational<long>.One));
        }
        private static CombatantDefinition ReadCombatant(JsonElement element)
        {
            RisingMeterDefinition? progression = ReadRisingMeter(element, "progression");
            Rational<long>? firstTurnDelay = ExactOrNull(element, "firstTurnDelay");
            if (firstTurnDelay is Rational<long> delay && delay < Rational<long>.Zero)
            {
                throw new FormatException($"\"firstTurnDelay\" can't be negative, and is {delay}: {Shortened(element)}");
            }
#pragma warning disable IDE0305 // Simplify collection initialization, given that changing it here could chance semantics
            return new CombatantDefinition(Text(element, "name"), Flag(element, "player", false), Flag(element, "canBeKilled", false), Whole(element, "health", 100),
                Whole(element, "speed", 10), Whole(element, "defense", 10), WholeOrNull(element, "guard"), WholeOrNull(element, "attack"), WholeOrNull(element, "precision"),
                WholeOrNull(element, "evasion"), Exact(element, "minRatio", new Rational<long>(-3, 1)), Exact(element, "maxRatio", new Rational<long>(3, 1)),
                ReadRisingMeter(element, "mp"), ReadRisingMeter(element, "charge"), progression, FloatingOrNull(element, "vibe"),
                List(element, "choices").Select(choice => choice.GetString() ?? throw new FormatException("A combatant's choices are names")).ToList(),
                element.TryGetProperty("ai", out JsonElement ai) && ai.ValueKind == JsonValueKind.String ? ai.GetString() : null,
                firstTurnDelay, Flag(element, "deathWins", false));
#pragma warning restore IDE0305 // Simplify collection initialization
        }
        #endregion
    }
}
