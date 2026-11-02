// Windows/src/Svaram.App/Hub/RecordViewModel.cs
// View model for Record & Structure tab in Svaram Hub

using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Svaram.Core.Api;
using Svaram.Core.Session;

namespace Svaram.App.Hub;

public sealed partial class RecordViewModel : ObservableObject
{
    private readonly DictationStateMachine _stateMachine;

    [ObservableProperty]
    private string _selectedModeId = "smart_contextual";

    [ObservableProperty]
    private string _customStylePrompt = string.Empty;

    [ObservableProperty]
    private string _latestOutputText = string.Empty;

    [ObservableProperty]
    private string _statusText = "Ready to record";

    [ObservableProperty]
    private bool _isRecording;

    public ObservableCollection<OutputModeDto> AvailableModes { get; } = new();

    public RecordViewModel(DictationStateMachine stateMachine)
    {
        _stateMachine = stateMachine ?? throw new ArgumentNullException(nameof(stateMachine));
        _stateMachine.StateChanged += OnStateMachineChanged;

        PopulateDefaultModes();
    }

    private void PopulateDefaultModes()
    {
        AvailableModes.Add(new OutputModeDto("smart_contextual", "Smart Contextual", "Smart", "Adapts formatting to active app context", "sparkles", true, null));
        AvailableModes.Add(new OutputModeDto("polish", "Clean Polish", "Polish", "Cleans ums and stutters while preserving tone", "wand", false, null));
        AvailableModes.Add(new OutputModeDto("direct", "Direct Verbatim", "Direct", "Exact literal transcript with zero rewriting", "mic", false, null));
        AvailableModes.Add(new OutputModeDto("structured_prompt", "Structured Prompt", "Prompt", "Clear, actionable AI instructions", "terminal", false, null));
        AvailableModes.Add(new OutputModeDto("key_points", "Key Points", "Bullets", "Concise bulleted summary", "list", false, null));
        AvailableModes.Add(new OutputModeDto("formal", "Formal Note", "Formal", "Professional executive tone", "envelope", false, null));
        AvailableModes.Add(new OutputModeDto("short", "Short Summary", "Short", "One or two concise sentences", "compress", false, null));
        AvailableModes.Add(new OutputModeDto("long", "Long Detail", "Long", "Comprehensive structured expansion", "expand", false, null));
    }

    private void OnStateMachineChanged(SessionState oldState, SessionState newState)
    {
        IsRecording = newState == SessionState.Recording;
        StatusText = newState switch
        {
            SessionState.Recording => "Listening... speak clearly",
            SessionState.Uploading => "Polishing voice note...",
            SessionState.Inserting => "Inserting into target window...",
            SessionState.Completed => "Completed",
            SessionState.Failed => _stateMachine.CurrentError?.Title ?? "Error",
            _ => "Ready to record"
        };

        if (newState == SessionState.Completed && _stateMachine.CurrentResponse != null)
        {
            LatestOutputText = _stateMachine.CurrentResponse.Text;
        }
    }

    [RelayCommand]
    public void ToggleRecord()
    {
        if (IsRecording)
        {
            // Trigger simulated stop for testing
            _stateMachine.Cancel();
        }
        else
        {
            _stateMachine.StartRecording(DateTimeOffset.UtcNow);
        }
    }

    [RelayCommand]
    public void SelectMode(string modeId)
    {
        SelectedModeId = modeId;
    }
}
