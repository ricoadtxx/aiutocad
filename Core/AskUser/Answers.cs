using System.Text.Json.Nodes;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Draw;

namespace Aiutocad.Core.AskUser;

/// <summary>User answer. Cancel is not an answer: the agent loop models it (ToolOutcome.UserCancelled).</summary>
public abstract record Answer
{
    private protected Answer() { }
}

/// <summary>Value may be free text that is not in the suggested options.</summary>
public sealed record ChoiceAnswer(string Value) : Answer;

public sealed record MultiChoiceAnswer(IReadOnlyList<string> Values) : Answer;

/// <summary>Unit is canonical (see Units); null for dimensionless numbers.</summary>
public sealed record NumberAnswer(double Value, string? Unit) : Answer;

public sealed record TextAnswer(string Value) : Answer;

public sealed record ConfirmAnswer(bool Value) : Answer;

/// <summary>2D point in drawing units (WCS).</summary>
public sealed record PointAnswer(double X, double Y) : Answer;

public static class AskUserAnswers
{
    /// <summary>Call again after every change of an answer.</summary>
    public static IReadOnlyList<ToolError> Validate(AskUserParams q, IReadOnlyDictionary<string, Answer> answers)
    {
        var errors = new List<ToolError>();
        if (q?.Questions is null)
        {
            errors.Add(new ToolError("$", "Questions are missing."));
            return errors;
        }
        if (answers is null)
        {
            errors.Add(new ToolError("$.answers", "Answers are missing."));
            return errors;
        }
        var ids = q.Questions.Where(x => x?.Id is not null).Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in answers.Keys.Where(k => !ids.Contains(k)))
        {
            errors.Add(new ToolError($"$.answers.{id}", $"No question with id '{id}'."));
        }
        for (var i = 0; i < q.Questions.Count; i++)
        {
            var question = q.Questions[i];
            if (question?.Id is null)
            {
                errors.Add(new ToolError($"$.questions[{i}]", "Question or its id is missing."));
                continue;
            }
            var p = $"$.answers.{question.Id}";
            if (!answers.TryGetValue(question.Id, out var a) || a is null)
            {
                errors.Add(new ToolError(p, "Missing answer."));
                continue;
            }
            var e = Check(question, a);
            if (e is not null)
            {
                errors.Add(new ToolError(p, e));
            }
        }
        return errors;
    }

    private static string? Check(Question q, Answer a)
    {
        switch (q.Type, a)
        {
            case (QuestionType.Choice, ChoiceAnswer c):
                return string.IsNullOrWhiteSpace(c.Value) ? "Answer must not be blank." : null;
            case (QuestionType.MultiChoice, MultiChoiceAnswer m):
                var v = m.Values;
                if (v is null || v.Count == 0 || v.Any(string.IsNullOrWhiteSpace))
                {
                    return "Select at least one non-blank value.";
                }
                return v.Select(x => x.Trim()).Distinct(StringComparer.Ordinal).Count() == v.Count ? null : "Values must be unique.";
            case (QuestionType.Text, TextAnswer t):
                return string.IsNullOrWhiteSpace(t.Value) ? "Answer must not be blank." : null;
            case (QuestionType.Confirm, ConfirmAnswer):
                return null;
            case (QuestionType.PickInDrawing, PointAnswer pt):
                return PointError(pt);
            case (QuestionType.Number, NumberAnswer n):
                return CheckNumber(q, n);
            default:
                return $"Answer kind does not match question type '{q.Type}'.";
        }
    }

    /// <summary>Null when both coordinates are usable.</summary>
    public static string? PointError(PointAnswer p) =>
        double.IsFinite(p.X) && double.IsFinite(p.Y)
        && Math.Abs(p.X) <= DrawRules.MaxCoordinate && Math.Abs(p.Y) <= DrawRules.MaxCoordinate
            ? null
            : $"Point coordinates must be finite and within +/-{DrawRules.MaxCoordinate}.";

    private static string? CheckNumber(Question q, NumberAnswer n)
    {
        if (!double.IsFinite(n.Value))
        {
            return "Number must be finite.";
        }
        if (q.Quantity is not { } quantity)
        {
            return "Number question has no quantity.";
        }
        if (!Units.TryResolve(n.Unit, quantity, out _, out var error))
        {
            return error;
        }
        if (q.Integer && !double.IsInteger(n.Value))
        {
            return "A whole number is required.";
        }
        if (q.Min is { } min && n.Value < min)
        {
            return $"Must be at least {min}.";
        }
        if (q.Max is { } max && n.Value > max)
        {
            return $"Must be at most {max}.";
        }
        return null;
    }

    /// <summary>Validates, then builds the tool result for the model. Never throws.</summary>
    public static ToolResult ToResult(AskUserParams q, IReadOnlyDictionary<string, Answer> answers)
    {
        var errors = Validate(q, answers);
        if (errors.Count > 0)
        {
            return ToolResult.Failure(errors);
        }
        var o = new JsonObject();
        foreach (var question in q.Questions)
        {
            o[question.Id] = answers[question.Id] switch
            {
                ChoiceAnswer c => JsonValue.Create(c.Value),
                TextAnswer t => JsonValue.Create(t.Value),
                ConfirmAnswer b => JsonValue.Create(b.Value),
                MultiChoiceAnswer m => new JsonArray(m.Values.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
                NumberAnswer n => Number(question, n),
                PointAnswer pt => new JsonArray(pt.X, pt.Y),
                _ => null,
            };
        }
        return ToolResult.Success(new JsonObject { ["answers"] = o });
    }

    private static JsonObject Number(Question question, NumberAnswer n)
    {
        var o = new JsonObject { ["value"] = n.Value };
        // Validated above, so the unit resolves; store the canonical symbol (null for dimensionless).
        if (question.Quantity is { } quantity
            && Units.TryResolve(n.Unit, quantity, out var canonical, out _)
            && canonical is not null)
        {
            o["unit"] = canonical;
        }
        return o;
    }
}
