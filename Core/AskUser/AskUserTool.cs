using System.Text.Json.Nodes;
using Aiutocad.Core.Tools;

namespace Aiutocad.Core.AskUser;

public static class AskUserTool
{
    public static ToolDefinition Definition { get; } = Make();

    private static ToolDefinition Make()
    {
        var def = ToolDefinition.Create<AskUserParams>(
            "ask_user",
            "Ask the user clarifying questions. Ask only what cannot be read from the drawing with read-only tools first. "
            + "At most 4 questions in one call; combine them. Types: choice, multi_choice, number, text, confirm, pick_in_drawing (a location the user points at in the drawing, answered as [x, y]). "
            + "Options are suggestions; the user may type another answer. "
            + "For physical numbers (length, elevation, area, volume, angle) set quantity; the user must give an explicit metric unit. "
            + "min and max are only allowed for dimensionless numbers. The result contains one answer per question id.",
            ToolCategory.Util,
            writes: false);
        // Schema is built once and shared; set the array bounds here, before anyone reads it.
        var questions = (JsonObject)def.ParametersSchema["properties"]!["questions"]!;
        questions["minItems"] = 1;
        questions["maxItems"] = AskUserParams.MaxQuestions;
        return def;
    }
}
