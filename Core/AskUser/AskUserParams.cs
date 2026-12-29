using System.ComponentModel;
using System.Text.RegularExpressions;
using Aiutocad.Core.Tools;

namespace Aiutocad.Core.AskUser;

public enum QuestionType
{
    Choice,
    MultiChoice,
    Number,
    Text,
    Confirm,
    PickInDrawing,
}

public sealed record Question(
    [property: Description("Short unique id, lowercase letters, digits and underscore, starting with a letter (e.g. wall_height).")] string Id,
    [property: Description("The question shown to the user, in the user's language.")] string Prompt,
    [property: Description("Answer type: choice (pick one), multi_choice (pick several), number, text, confirm (yes/no), pick_in_drawing (one point [x, y] in drawing units, WCS, picked or typed).")] QuestionType Type,
    [property: Description("For choice and multi_choice only: 2 to 8 distinct suggestions. They are only suggestions; the user may type another answer.")] IReadOnlyList<string>? Options = null,
    [property: Description("For number only, required. Physical quantity (length, elevation, area, volume, angle) or dimensionless (counts, ratios, factors). The user must give an explicit metric unit for physical quantities.")] Quantity? Quantity = null,
    [property: Description("For number only: require a whole number. Only valid with quantity dimensionless.")] bool Integer = false,
    [property: Description("For number only: inclusive minimum. Only allowed with quantity dimensionless.")] double? Min = null,
    [property: Description("For number only: inclusive maximum. Only allowed with quantity dimensionless.")] double? Max = null);

[Description("Questions to ask the user in one card.")]
public sealed partial record AskUserParams(
    [property: Description("1 to 4 questions. Ask only what cannot be read from the drawing.")] IReadOnlyList<Question> Questions) : IToolParameters
{
    public const int MaxQuestions = 4;

    public IReadOnlyList<ToolError> Validate()
    {
        var errors = new List<ToolError>();
        if (Questions is null || Questions.Count is < 1 or > MaxQuestions)
        {
            errors.Add(new ToolError("$.questions", $"Ask between 1 and {MaxQuestions} questions per call.", $"An array of 1 to {MaxQuestions} questions"));
            return errors;
        }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < Questions.Count; i++)
        {
            var q = Questions[i];
            var p = $"$.questions[{i}]";
            if (q is null)
            {
                errors.Add(new ToolError(p, "Question must not be null."));
                continue;
            }
            if (q.Id is null || !IdPattern().IsMatch(q.Id))
            {
                errors.Add(new ToolError($"{p}.id", "Invalid id.", "Lowercase letters, digits and underscore, starting with a letter, max 32 characters"));
            }
            else if (!ids.Add(q.Id))
            {
                errors.Add(new ToolError($"{p}.id", $"Duplicate id '{q.Id}'.", "Unique ids"));
            }
            if (string.IsNullOrWhiteSpace(q.Prompt))
            {
                errors.Add(new ToolError($"{p}.prompt", "Prompt must not be empty."));
            }
            ValidateKind(q, p, errors);
        }
        return errors;
    }

    private static void ValidateKind(Question q, string p, List<ToolError> errors)
    {
        var choice = q.Type is QuestionType.Choice or QuestionType.MultiChoice;
        if (choice)
        {
            var o = q.Options;
            if (o is null || o.Count is < 2 or > 8 || o.Any(string.IsNullOrWhiteSpace)
                || o.Select(x => x.Trim()).Distinct(StringComparer.Ordinal).Count() != o.Count)
            {
                errors.Add(new ToolError($"{p}.options", "Choice questions need 2 to 8 distinct, non-blank options.", "An array of 2 to 8 distinct strings"));
            }
        }
        else if (q.Options is not null)
        {
            errors.Add(new ToolError($"{p}.options", "Options are only allowed for choice and multi_choice.", "Omit options"));
        }

        if (q.Type != QuestionType.Number)
        {
            if (q.Quantity is not null || q.Integer || q.Min is not null || q.Max is not null)
            {
                errors.Add(new ToolError(p, "quantity, integer, min and max are only allowed for number questions.", "Omit them"));
            }
            return;
        }
        if (q.Quantity is null)
        {
            errors.Add(new ToolError($"{p}.quantity", "Number questions require quantity.", "length, elevation, area, volume, angle or dimensionless"));
            return;
        }
        var physical = q.Quantity != Aiutocad.Core.AskUser.Quantity.Dimensionless;
        if (q.Integer && physical)
        {
            errors.Add(new ToolError($"{p}.integer", "integer is only allowed with quantity dimensionless.", "Omit integer"));
        }
        // shortcut: no unit conversion factors yet, so a range cannot be checked against a user-chosen unit.
        if (physical && (q.Min is not null || q.Max is not null))
        {
            errors.Add(new ToolError($"{p}.min", "min and max are only allowed with quantity dimensionless for now.", "Omit min and max"));
        }
        if ((q.Min is { } a && !double.IsFinite(a)) || (q.Max is { } b && !double.IsFinite(b))
            || (q.Min is { } lo && q.Max is { } hi && lo > hi))
        {
            errors.Add(new ToolError($"{p}.min", "min and max must be finite and min <= max.", "min <= max"));
        }
    }

    [GeneratedRegex(@"^[a-z][a-z0-9_]{0,31}\z")]
    private static partial Regex IdPattern();
}
