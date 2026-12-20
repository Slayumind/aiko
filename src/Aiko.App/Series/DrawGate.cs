using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Aiko.App;

/// The one rule of every part of the window (D-566): it is drawn again only when what it shows
/// changed. A part drawn anew makes new elements, and the hover, an open tip or a card under the
/// mouse start again: the window blinks. A part keeps a gate and passes it the data it draws from.
///
///     if (_listGate.Changed(view.Groups, view.SessionId, times))
///     {
///         DrawList(view);
///     }
sealed class DrawGate
{
    private string? _drawnFrom;

    /// True once for each new set of data; false while it is the same as the last one drawn.
    public bool Changed(params object?[] data)
    {
        var key = ViewKey.Of(data);
        if (key == _drawnFrom)
        {
            return false;
        }

        _drawnFrom = key;
        return true;
    }

    /// The next call draws whatever it is given: for a part that was drawn by other means.
    public void Forget() => _drawnFrom = null;
}

/// A text that is the same for two sets of data with the same content: records, structs, tuples and
/// lists by what they hold, other objects (a terminal, a control) by who they are. A struct is a copy
/// each time it is read, so by who it is it would never be the same: the pairs of a dictionary once
/// made the list of the window anew on every draw.
static class ViewKey
{
    public static string Of(params object?[] data)
    {
        var text = new StringBuilder();
        foreach (var item in data)
        {
            Write(text, item, 0);
            text.Append('|');
        }

        return text.ToString();
    }

    private static void Write(StringBuilder text, object? value, int depth)
    {
        switch (value)
        {
            case null:
                text.Append('∅');
                return;
            case string word:
                text.Append('"').Append(word.Replace("\"", "\\\"", StringComparison.Ordinal)).Append('"');
                return;
            case IFormattable plain when value.GetType().IsPrimitive || value is Enum or decimal or DateTimeOffset or DateTime or DateOnly or TimeSpan:
                text.Append(plain.ToString(null, CultureInfo.InvariantCulture));
                return;
            case bool flag:
                text.Append(flag ? 'T' : 'F');
                return;

            // A tuple, as the signs and counts of an environment, by what it holds: written by who
            // it is, the same counts drew the column again on every event.
            case System.Runtime.CompilerServices.ITuple tuple when depth < 12:
                text.Append('(');
                for (var at = 0; at < tuple.Length; at++)
                {
                    Write(text, tuple[at], depth + 1);
                    text.Append(',');
                }

                text.Append(')');
                return;
            case IEnumerable items when depth < 12:
                text.Append('[');
                foreach (var item in items)
                {
                    Write(text, item, depth + 1);
                    text.Append(',');
                }

                text.Append(']');
                return;
        }

        var type = value.GetType();
        if (depth < 12 && (IsRecord(type) || type.IsValueType))
        {
            text.Append(type.Name).Append('{');
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length == 0)
                {
                    text.Append(property.Name).Append('=');
                    Write(text, property.GetValue(value), depth + 1);
                    text.Append(';');
                }
            }

            text.Append('}');
            return;
        }

        text.Append(type.Name).Append('#').Append(RuntimeHelpers.GetHashCode(value));
    }

    /// A record class or struct: the compiler gives it EqualityContract or PrintMembers.
    private static bool IsRecord(Type type) =>
        type.GetMethod("PrintMembers", BindingFlags.NonPublic | BindingFlags.Instance) is not null
        || type.GetProperty("EqualityContract", BindingFlags.NonPublic | BindingFlags.Instance) is not null;
}
