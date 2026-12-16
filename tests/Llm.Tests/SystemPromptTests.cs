namespace Aiutocad.Llm.Tests;

public sealed class SystemPromptTests
{
    [Fact]
    public void Prompt_terisi_dan_menyebut_ask_user()
    {
        Assert.False(string.IsNullOrWhiteSpace(SystemPrompt.Text));
        Assert.Contains("ask_user", SystemPrompt.Text);
    }
}
