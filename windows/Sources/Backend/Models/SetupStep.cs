namespace Svaram.Models;

/// <summary>Represents one onboarding setup checklist row and its completion status.</summary>
public sealed record SetupStep(SetupStepID Id, string Title, string Detail, bool IsComplete)
{
    /// <summary>Builds the ordered list of four setup steps with the supplied completion states.</summary>
    public static IReadOnlyList<SetupStep> CreateDefaultSteps(
        bool isMicrophoneComplete = false,
        bool isAccessibilityComplete = false,
        bool isShortcutComplete = true,
        bool isTryItComplete = false) =>
    [
        new SetupStep(
            SetupStepID.Microphone,
            SetupStepID.Microphone.GetTitle(),
            SetupStepID.Microphone.GetDetail(),
            isMicrophoneComplete),
        new SetupStep(
            SetupStepID.Accessibility,
            SetupStepID.Accessibility.GetTitle(),
            SetupStepID.Accessibility.GetDetail(),
            isAccessibilityComplete),
        new SetupStep(
            SetupStepID.Shortcut,
            SetupStepID.Shortcut.GetTitle(),
            SetupStepID.Shortcut.GetDetail(),
            isShortcutComplete),
        new SetupStep(
            SetupStepID.TryIt,
            SetupStepID.TryIt.GetTitle(),
            SetupStepID.TryIt.GetDetail(),
            isTryItComplete),
    ];
}
