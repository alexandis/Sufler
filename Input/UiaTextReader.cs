using System;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Sufler.Input;

internal enum FieldReadStatus
{
    Ok,
    Password,
    NoFocusedElement,
    NoTextPattern,
    NotEditable,
    NoCaret,
    TextSelected,
    Failed,
    TimedOut
}

// Element describes the focused control for diagnostics (never its text).
internal sealed record FieldRead(FieldReadStatus Status, string Before, string After, bool ReachedStart, string Element)
{
    public static FieldRead Fail(FieldReadStatus status, string element)
    {
        return new FieldRead(status, string.Empty, string.Empty, false, element);
    }
}

// Reads the text around the caret of the focused editable field through UI Automation.
internal static class UiaTextReader
{
    private const int MaxBefore = 1500;
    private const int MaxAfter = 600;
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(600);

    public static async Task<FieldRead> ReadAsync()
    {
        // Cross-process calls can hang on a busy target, so they never run on the UI thread.
        var read = Task.Run(Read);
        var finished = await Task.WhenAny(read, Task.Delay(Timeout));
        return finished == read ? await read : FieldRead.Fail(FieldReadStatus.TimedOut, string.Empty);
    }

    private static FieldRead Read()
    {
        var description = string.Empty;
        try
        {
            var element = AutomationElement.FocusedElement;
            if (element == null)
            {
                return FieldRead.Fail(FieldReadStatus.NoFocusedElement, description);
            }
            description = Describe(element);
            if (element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty) is true)
            {
                return FieldRead.Fail(FieldReadStatus.Password, description);
            }
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern))
            {
                return FieldRead.Fail(FieldReadStatus.NoTextPattern, description);
            }
            var selection = ((TextPattern)pattern).GetSelection();
            if (selection.Length != 1)
            {
                return FieldRead.Fail(FieldReadStatus.NoCaret, description);
            }
            var caret = selection[0];
            if (caret.CompareEndpoints(TextPatternRangeEndpoint.Start, caret, TextPatternRangeEndpoint.End) != 0)
            {
                return FieldRead.Fail(FieldReadStatus.TextSelected, description);
            }
            if (!IsEditable(element, caret))
            {
                return FieldRead.Fail(FieldReadStatus.NotEditable, description);
            }
            var before = caret.Clone();
            var moved = before.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -MaxBefore);
            var after = caret.Clone();
            after.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, MaxAfter);
            return new FieldRead(FieldReadStatus.Ok, before.GetText(-1), after.GetText(-1), Math.Abs(moved) < MaxBefore, description);
        }
        catch (Exception ex)
        {
            // Providers throw many different exception types (element gone, COM errors, timeouts).
            return FieldRead.Fail(FieldReadStatus.Failed, $"{description} {ex.GetType().Name}".Trim());
        }
    }

    // Edit boxes report it through the Value pattern; rich editors and documents (Notepad, Word,
    // web editors) through the read-only attribute of their text.
    private static bool IsEditable(AutomationElement element, TextPatternRange caret)
    {
        if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var value))
        {
            return !((ValuePattern)value).Current.IsReadOnly;
        }
        if (caret.GetAttributeValue(TextPattern.IsReadOnlyAttribute) is bool readOnly)
        {
            return !readOnly;
        }
        return element.Current.ControlType == ControlType.Edit;
    }

    private static string Describe(AutomationElement element)
    {
        var current = element.Current;
        return $"{current.ControlType.ProgrammaticName} class={current.ClassName} framework={current.FrameworkId}";
    }
}
