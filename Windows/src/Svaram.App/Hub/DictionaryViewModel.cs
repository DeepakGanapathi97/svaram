// Windows/src/Svaram.App/Hub/DictionaryViewModel.cs
// View model for Dictionaries tab managing custom vocabulary and proper nouns

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Svaram.App.Hub;

public sealed partial class DictionaryViewModel : ObservableObject
{
    [ObservableProperty]
    private string _newWordInput = string.Empty;

    public ObservableCollection<string> Words { get; } = new();

    public DictionaryViewModel()
    {
        // Default technical vocabulary
        Words.Add("Svaram");
        Words.Add("Antigravity");
        Words.Add("GraphQL");
        Words.Add("Next.js");
        Words.Add("Razorpay");
        Words.Add("WASAPI");
    }

    [RelayCommand]
    public void AddWord()
    {
        var trimmed = NewWordInput.Trim();
        if (!string.IsNullOrEmpty(trimmed) && !Words.Contains(trimmed))
        {
            Words.Add(trimmed);
            NewWordInput = string.Empty;
        }
    }

    [RelayCommand]
    public void RemoveWord(string word)
    {
        Words.Remove(word);
    }
}
