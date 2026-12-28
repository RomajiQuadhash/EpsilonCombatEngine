using Combatants;
using Rationalz;
using System.Numerics;

namespace Combat
{
    /// <summary>
    /// One thing a beat of an Option does to a target, as config describes it. It isn't an action: it is what an Option uses to make one.
    /// Times here are exact fractions, and the action it makes has them as the timeline's kind of number.
    /// To add a kind of effect, add a record here and the EffectAction it makes.
    /// </summary>
    /// <remarks>Claude written, Romaji approved</remarks>
    public abstract record Effect
    {
        /// <summary>
        /// The power of the damage this deals, if it deals any. 0 unless overridden. A Direct Hit's bonus is worked out from the sum of these.
        /// </summary>
        public virtual Rational<long> DamagePower => Rational<long>.Zero;
        /// <summary>
        /// The chance this happens when its beat hits. Null, unless overridden, for something that always does.
        /// </summary>
        public virtual Rational<long>? ChanceToHappen => null;
        /// <summary>
        /// Makes the action that does this, for one user and one target.
        /// </summary>
        /// <typeparam name="T">The numeric type used for the combat's timeline</typeparam>
        /// <param name="userSlot">The slot of the combatant doing it</param>
        /// <param name="targetSlot">The slot of whoever it is done to</param>
        /// <param name="powerMultiplier">What to multiply the power of any damage by: less than 1 for a Barely hit. Anything that isn't damage takes no notice</param>
        public abstract EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier) where T : INumber<T>;
    }
    /// <summary>
    /// Damage over time: a damage phase. Power × the user's Attack is the total before Defense, spread evenly over the ticks.
    /// </summary>
    /// <param name="Power">How strong it is. With Attack equal to Defense and no Guard, this is the health it takes in total</param>
    /// <param name="Duration">How long the damage keeps coming. More than 0</param>
    /// <param name="Ticks">How many ticks the damage lands in. 1 or more, and the duration has to divide into them on a whole-number timeline</param>
    public sealed record DamageOverTime(Rational<long> Power, Rational<long> Duration, int Ticks) : Effect
    {
        /// <inheritdoc/>
        public override Rational<long> DamagePower => Power;
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new DamageOverTimeAction<T>(userSlot, targetSlot, Power * powerMultiplier, AttackWorking.ToTime<T>(Duration), Ticks);
        }
    }
    /// <summary>
    /// A bleed: damage over time that also lets the target's health go below 0 while it lasts.
    /// </summary>
    /// <param name="Power">How strong it is, as for DamageOverTime</param>
    /// <param name="Duration">How long the bleed lasts. More than 0</param>
    /// <param name="Ticks">How many ticks the damage lands in. 1 or more</param>
    public sealed record Bleed(Rational<long> Power, Rational<long> Duration, int Ticks) : Effect
    {
        /// <inheritdoc/>
        public override Rational<long> DamagePower => Power;
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new BleedAction<T>(userSlot, targetSlot, Power * powerMultiplier, AttackWorking.ToTime<T>(Duration), Ticks);
        }
    }
    /// <summary>
    /// Damage all at once. Power × the user's Attack is the amount before Defense. The Guard has no say in it.
    /// </summary>
    /// <param name="Power">How strong it is</param>
    public sealed record InstantDamage(Rational<long> Power) : Effect
    {
        /// <inheritdoc/>
        public override Rational<long> DamagePower => Power;
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new InstantDamageAction<T>(userSlot, targetSlot, Power * powerMultiplier);
        }
    }
    /// <summary>
    /// Healing all at once. It isn't scaled by anything.
    /// </summary>
    /// <param name="Amount">How much health. 0 or more</param>
    public sealed record InstantHeal(int Amount) : Effect
    {
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new InstantHealAction<T>(userSlot, targetSlot, Amount);
        }
    }
    /// <summary>
    /// Healing over time, spread evenly over the ticks.
    /// </summary>
    /// <param name="Amount">How much health in total. More than 0</param>
    /// <param name="Duration">How long it takes. More than 0</param>
    /// <param name="Ticks">How many ticks it lands in. 1 or more</param>
    public sealed record HealOverTime(int Amount, Rational<long> Duration, int Ticks) : Effect
    {
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new HealOverTimeAction<T>(userSlot, targetSlot, new Rational<long>(Amount, 1), AttackWorking.ToTime<T>(Duration), Ticks);
        }
    }
    /// <summary>
    /// A temporary change to one of the target's stats. A target that doesn't have the stat is left alone.
    /// </summary>
    /// <param name="Stat">Which stat</param>
    /// <param name="RatioChange">How much Ratio to add. Negative for a debuff</param>
    /// <param name="Duration">How long it stays. 0 or more</param>
    /// <param name="EndsWhenUserDown">True if it ends early when the user is knocked out or killed</param>
    /// <param name="Chance">The chance it happens when the beat hits. Null for always</param>
    public sealed record ChangeStat(CombatStats Stat, Rational<long> RatioChange, Rational<long> Duration, bool EndsWhenUserDown = false, Rational<long>? Chance = null) : Effect
    {
        /// <inheritdoc/>
        public override Rational<long>? ChanceToHappen => Chance;
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new ChangeStatAction<T>(userSlot, targetSlot, Stat, RatioChange, AttackWorking.ToTime<T>(Duration), EndsWhenUserDown);
        }
    }
    /// <summary>
    /// A status effect on the target for a length of time, owned by the user.
    /// </summary>
    /// <param name="Status">Which status</param>
    /// <param name="Duration">How long it stays. 0 or more</param>
    /// <param name="EndsWhenUserDown">True if it ends early when the user is knocked out or killed</param>
    /// <param name="Chance">The chance it happens when the beat hits. Null for always</param>
    public sealed record ApplyStatus(StatusEffects Status, Rational<long> Duration, bool EndsWhenUserDown = false, Rational<long>? Chance = null) : Effect
    {
        /// <inheritdoc/>
        public override Rational<long>? ChanceToHappen => Chance;
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new ApplyStatusAction<T>(userSlot, targetSlot, Status, AttackWorking.ToTime<T>(Duration), EndsWhenUserDown);
        }
    }
    /// <summary>
    /// Brings a knocked out target back. It does nothing to one that isn't knocked out.
    /// </summary>
    /// <param name="Health">The health to come back at. More than 0. Anything above the target's maximum counts as its maximum</param>
    public sealed record Revive(int Health) : Effect
    {
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new ReviveAction<T>(userSlot, targetSlot, Health);
        }
    }
    /// <summary>
    /// Adds to or takes from one of the target's meters (MP, Charge, Progression, Vibe) all at once. A target without that meter is left alone.
    /// </summary>
    /// <param name="Meter">Which meter</param>
    /// <param name="Amount">How much to add. Negative to take away</param>
    public sealed record ChangeMeter(MeterTypes Meter, Rational<long> Amount) : Effect
    {
        /// <inheritdoc/>
        public override EffectAction<T> CreateAction<T>(int userSlot, int targetSlot, Rational<long> powerMultiplier)
        {
            return new ChangeMeterAction<T>(userSlot, targetSlot, Meter, Amount);
        }
    }
}
