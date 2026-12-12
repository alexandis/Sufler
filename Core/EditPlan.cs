using System.Linq;

namespace Sufler.Core;

// Minimal edit at the caret: delete N text elements, then type the new tail.
public readonly record struct EditPlan(int Backspaces, string Insert)
{
    public bool IsEmpty => Backspaces == 0 && Insert.Length == 0;

    public static EditPlan Create(string oldText, string newText)
    {
        var oldElements = TextElements.Split(oldText);
        var newElements = TextElements.Split(newText);
        var common = 0;
        while (common < oldElements.Count && common < newElements.Count && oldElements[common] == newElements[common])
        {
            common++;
        }
        return new EditPlan(oldElements.Count - common, string.Concat(newElements.Skip(common)));
    }
}
