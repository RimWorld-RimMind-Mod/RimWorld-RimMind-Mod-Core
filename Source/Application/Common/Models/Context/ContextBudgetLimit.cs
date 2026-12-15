using System;

namespace RimMind.Application.Common.Models.Context
{
    /// <summary>
    /// Unit discriminator preventing ratio budgets from colliding with absolute token budgets.
    /// </summary>
    public enum ContextBudgetUnit
    {
        Unlimited = 0,
        Ratio = 1,
        Tokens = 2
    }

    /// <summary>
    /// Strongly typed context budget limit. Distinguishes fractional ratios of
    /// <see cref="RimMindDefaults.DefaultTotalBudget"/> from literal token caps so values
    /// above 1.0 can never silently switch units.
    /// </summary>
    public readonly struct ContextBudgetLimit : IEquatable<ContextBudgetLimit>
    {
        private ContextBudgetLimit(ContextBudgetUnit unit, float value)
        {
            Unit = unit;
            Value = value;
        }

        public ContextBudgetUnit Unit { get; }
        public float Value { get; }

        public static ContextBudgetLimit Unlimited => new(ContextBudgetUnit.Unlimited, 0f);

        public static ContextBudgetLimit FromRatio(float ratio)
        {
            if (float.IsNaN(ratio) || float.IsInfinity(ratio) || ratio <= 0f)
                return Unlimited;
            return new ContextBudgetLimit(ContextBudgetUnit.Ratio, ratio);
        }

        public static ContextBudgetLimit FromTokens(float maxTokens)
        {
            if (float.IsNaN(maxTokens) || float.IsInfinity(maxTokens) || maxTokens <= 0f)
                return Unlimited;
            return new ContextBudgetLimit(ContextBudgetUnit.Tokens, maxTokens);
        }

        public bool Equals(ContextBudgetLimit other) => Unit == other.Unit && Value.Equals(other.Value);
        public override bool Equals(object? obj) => obj is ContextBudgetLimit other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)Unit * 397) ^ Value.GetHashCode();
            }
        }
        public static bool operator ==(ContextBudgetLimit left, ContextBudgetLimit right) => left.Equals(right);
        public static bool operator !=(ContextBudgetLimit left, ContextBudgetLimit right) => !left.Equals(right);
        public override string ToString() => Unit switch
        {
            ContextBudgetUnit.Ratio => $"{Value:F2}x",
            ContextBudgetUnit.Tokens => $"{Value:F0} tokens",
            _ => "unlimited"
        };
    }
}
