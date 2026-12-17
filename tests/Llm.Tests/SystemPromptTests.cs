namespace Aiutocad.Llm.Tests;

public sealed class SystemPromptTests
{
    [Fact]
    public void Prompt_terisi_dan_menyebut_ask_user()
    {
        Assert.False(string.IsNullOrWhiteSpace(SystemPrompt.Text));
        Assert.Contains("ask_user", SystemPrompt.Text);
        Assert.Contains("never ask the question as plain text", SystemPrompt.Text);
    }

    [Fact]
    public void Prompt_mengatur_tool_tulis_dan_satuan()
    {
        Assert.Contains("read-only tools first", SystemPrompt.Text);
        Assert.Contains("confirmation card", SystemPrompt.Text);
        Assert.Contains("do not retry the same write", SystemPrompt.Text);
        Assert.Contains("never from a guess", SystemPrompt.Text);
    }
}
