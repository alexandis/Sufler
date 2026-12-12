using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Sufler.Core;

public enum SuggestionTrigger
{
    // A pause after typing.
    Typing,

    // A pause after a click that placed the caret in the text.
    Click
}

public delegate Task<GrammarSuggestions> GrammarCheck
(
    SuggestionContext context,
    bool onlyNewFindings,
    bool focusOnWord,
    CancellationToken token
);

public sealed record SuggestionPlan(List<Suggestion> Items, IReadOnlyList<string> GrammarKeys)
{
    public static readonly SuggestionPlan Empty = new([], []);
}

// Decides what to offer for a given caret context.
public static class SuggestionPlanner
{
    // grammar is null when grammar checking is off or not ready.
    public static async Task<SuggestionPlan> PlanAsync
    (
        SuggestionTrigger trigger,
        SuggestionContext context,
        LanguageDictionary? dictionary,
        SuggestionOptions options,
        bool correctPreviousWord,
        GrammarCheck? grammar,
        CancellationToken token
    )
    {
        var useGrammar = grammar != null && context.ParagraphWordCount >= 2;
        var grammarResult = GrammarSuggestions.Empty;
        var words = new List<Suggestion>();
        switch (context.Kind)
        {
            case ContextKind.InWord:
                if (trigger == SuggestionTrigger.Click && useGrammar)
                {
                    grammarResult = await grammar!(context, false, true, token);
                }
                if (dictionary != null)
                {
                    words = await Task.Run(() => SuggestionEngine.ForCurrentWord(context, dictionary, options, token), token);
                }
                break;
            case ContextKind.AfterWord when useGrammar:
                grammarResult = await grammar!(context, trigger == SuggestionTrigger.Typing, false, token);
                break;
            case ContextKind.AfterWord when correctPreviousWord && dictionary != null:
                words = await Task.Run(() => SuggestionEngine.ForPreviousWord(context, dictionary, options, token), token);
                break;
            case ContextKind.None when trigger == SuggestionTrigger.Click && useGrammar:
                grammarResult = await grammar!(context, false, false, token);
                break;
        }
        var items = grammarResult.Items.Concat(words).Take(options.MaxSuggestions).ToList();
        return new SuggestionPlan(items, grammarResult.Keys);
    }
}
