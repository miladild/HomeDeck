using HomeDeck.Shared.Models;

namespace HomeDeck.Core.Pages;

/// <summary>
/// Brings a live tile collection in step with a fresh snapshot by replacing only the tiles that
/// differ, so bound UI elements for unchanged tiles are left alone.
/// </summary>
public static class DeckButtonSync
{
    /// <summary>
    /// True when every field a tile renders, or acts on, has the same value. Compares contents, not
    /// list references: <see cref="DeckButton"/> record equality would compare <c>States</c> and <c>OnPress</c> by reference.
    /// </summary>
    public static bool LooksSame(DeckButton left, DeckButton right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        if (ReferenceEquals(left, right))
        {
            return true;
        }

        return string.Equals(left.Id, right.Id, StringComparison.Ordinal)
            && left.Column == right.Column
            && left.Row == right.Row
            && left.Span == right.Span
            && string.Equals(left.Title, right.Title, StringComparison.Ordinal)
            && string.Equals(left.Icon, right.Icon, StringComparison.Ordinal)
            && string.Equals(left.Color, right.Color, StringComparison.Ordinal)
            && string.Equals(left.CurrentStateId, right.CurrentStateId, StringComparison.Ordinal)
            && SameStates(left.States, right.States)
            && SameActions(left.OnPress, right.OnPress)
            && left.Kind == right.Kind
            && string.Equals(left.IconOff, right.IconOff, StringComparison.Ordinal)
            && left.State == right.State
            && left.Value == right.Value
            && string.Equals(left.Badge, right.Badge, StringComparison.Ordinal)
            && left.Destructive == right.Destructive
            && left.ConfirmBeforeRun == right.ConfirmBeforeRun
            && SameChildren(left.Children, right.Children);
    }

    /// <summary>
    /// Makes <paramref name="target"/> equal to <paramref name="source"/>: replaces each tile whose
    /// content changed, appends the new tail, and trims extras from the end. It never calls
    /// <c>Clear()</c>, so a bound list does not rebuild every row.
    /// </summary>
    public static void Apply(IList<DeckButton> target, IReadOnlyList<DeckButton> source)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);

        var shared = Math.Min(target.Count, source.Count);
        for (var index = 0; index < shared; index++)
        {
            if (!LooksSame(target[index], source[index]))
            {
                target[index] = source[index];
            }
        }

        while (target.Count < source.Count)
        {
            target.Add(source[target.Count]);
        }

        while (target.Count > source.Count)
        {
            target.RemoveAt(target.Count - 1);
        }
    }

    private static bool SameStates(IReadOnlyList<ButtonState> left, IReadOnlyList<ButtonState> right) =>
        left.Count == right.Count && left.SequenceEqual(right);

    /// <summary>True when both lists run the same actions with the same settings, in the same order.</summary>
    public static bool SameActions(IReadOnlyList<ActionInvocation> left, IReadOnlyList<ActionInvocation> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            var a = left[index];
            var b = right[index];
            if (!string.Equals(a.ActionId, b.ActionId, StringComparison.Ordinal)
                || a.Parameters.Count != b.Parameters.Count)
            {
                return false;
            }

            foreach (var (key, value) in a.Parameters)
            {
                if (!b.Parameters.TryGetValue(key, out var other) || !string.Equals(value, other, StringComparison.Ordinal))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool SameChildren(List<DeckButton>? left, List<DeckButton>? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        if (left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (!LooksSame(left[index], right[index]))
            {
                return false;
            }
        }

        return true;
    }
}
