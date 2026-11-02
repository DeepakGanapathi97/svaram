// Windows/tests/Svaram.Platform.Tests/ContextAndInsertionTests.cs
// Unit tests for AppCategoryMap, password field guards, and insertion workflows

using System;
using System.Threading.Tasks;
using Svaram.Core.Api;
using Svaram.Platform.Context;
using Svaram.Platform.Insertion;
using Xunit;

namespace Svaram.Platform.Tests;

public class ContextAndInsertionTests
{
    [Theory]
    [InlineData("Code", "Visual Studio Code - main.cs", "Code / IDE")]
    [InlineData("devenv", "Solution Explorer - Svaram", "Code / IDE")]
    [InlineData("WindowsTerminal", "pwsh.exe", "Code / IDE")]
    [InlineData("Cursor", "Cursor Editor", "Code / IDE")]
    [InlineData("antigravity", "Antigravity Assistant", "AI Assistant")]
    [InlineData("chatgpt", "ChatGPT Desktop", "AI Assistant")]
    [InlineData("OUTLOOK", "Inbox - user@example.com", "Email")]
    [InlineData("slack", "team-chat | Slack", "Messaging / Chat")]
    [InlineData("WhatsApp", "Chat with Priya", "Messaging / Chat")]
    [InlineData("Notepad", "Untitled - Notepad", "Notes / Docs")]
    [InlineData("WINWORD", "Document1 - Word", "Notes / Docs")]
    [InlineData("CalculatorApp", "Calculator", "General")]
    public void TestAppCategorizationMatchesMacOsParity(string processName, string windowTitle, string expectedCategory)
    {
        var category = AppCategoryMap.Categorize(processName, windowTitle);
        Assert.Equal(expectedCategory, category);
    }

    [Fact]
    public async Task TestPasswordFieldBlocksInsertion()
    {
        var context = new CapturedContext(
            new AppContextDto("Chrome", "browser"),
            ForegroundHwnd: IntPtr.Zero,
            IsPasswordField: true,
            ProcessId: 100
        );

        var result = await TextInserter.InsertTextAsync("my_secret_dictation", context);

        Assert.Equal(InsertionOutcome.BlockedPasswordField, result.Outcome);
        Assert.Equal("Can't dictate into password fields", result.StatusMessage);
    }

    [Fact]
    public async Task TestEmptyTextReturnsFallback()
    {
        var context = new CapturedContext(
            new AppContextDto("Notepad", "Notes / Docs"),
            ForegroundHwnd: IntPtr.Zero,
            IsPasswordField: false,
            ProcessId: 100
        );

        var result = await TextInserter.InsertTextAsync("", context);
        Assert.Equal(InsertionOutcome.CopiedFallback, result.Outcome);
    }

    [Fact]
    public async Task TestStandardTextInsertionSucceeds()
    {
        var context = new CapturedContext(
            new AppContextDto("Notepad", "Notes / Docs"),
            ForegroundHwnd: IntPtr.Zero,
            IsPasswordField: false,
            ProcessId: 100
        );

        var result = await TextInserter.InsertTextAsync("Hello world", context);
        Assert.Equal(InsertionOutcome.Inserted, result.Outcome);
        Assert.Equal("Inserted", result.StatusMessage);
    }
}
