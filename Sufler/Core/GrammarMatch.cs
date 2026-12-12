using System.Collections.Generic;

namespace Sufler.Core;

// One LanguageTool finding; Offset/Length are in UTF-16 units of the checked text.
public sealed record GrammarMatch
(
    int Offset,
    int Length,
    string Message,
    string ShortMessage,
    IReadOnlyList<string> Replacements,
    string RuleId
);
