using System;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Sufler.Input;

internal sealed record FieldText(string Before, string After, bool ReachedStart, bool IsPassword);

// Reads the text around the caret of the focused editable field through UI Automation.
// Returns null when the field does not expose its text, or when text is selected.
internal static class UiaTextReader
{
    private const int MaxBefore = 1500;
    private const int MaxAfter = 600;
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(400);

    public static async Task<FieldText?> ReadAsync()
    {
        // Cross-process calls can hang on a busy target, so they never run on the UI thread.
        var read = Task.Run(Read);
        var finished = await Task.WhenAny(read, Task.Delay(Timeout));
        return finished == read ? await read : null;
    }

    private static FieldText? Read()
    {
        try
        {
            var element = AutomationElement.FocusedElement;
            if (element == null)
            {
                return null;
            }
            if (element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty) is true)
            {
                return new FieldText(string.Empty, string.Empty, false, true);
            }
            if (!IsEditable(element) || !element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern))
            {
                return null;
            }
            var selection = ((TextPattern)pattern).GetSelection();
            if (selection.Length != 1)
            {
                return null;
            }
            var caret = selection[0];
            if (caret.CompareEndpoints(TextPatternRangeEndpoint.Start, caret, TextPatternRangeEndpoint.End) != 0)
            {
                return null;
            }
            var before = caret.Clone();
            var moved = before.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -MaxBefore);
            var after = caret.Clone();
            after.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, MaxAfter);
            return new FieldText(before.GetText(-1), after.GetText(-1), Math.Abs(moved) < MaxBefore, false);
        }
        catch (Exception)
        {
            // Providers throw many different exception types (element gone, COM errors, timeouts).
            return null;
        }
    }

    private static bool IsEditable(AutomationElement element)
    {
        if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var value))
        {
            return !((ValuePattern)value).Current.IsReadOnly;
        }
        return element.Current.ControlType == ControlType.Edit;
    }
}
