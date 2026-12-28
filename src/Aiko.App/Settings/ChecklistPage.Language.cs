using System.Windows;
using System.Windows.Controls;
using Aiko.Core;

namespace Aiko.App;

/// The answers of the checklist, for a page made again in another language: every word is picked when
/// its control is made, so the page is built anew and goes on where it stood.
sealed record ChecklistAnswers
{
    public ChecklistItem? Opened { get; init; }
    public string FirstName { get; init; } = "";
    public IReadOnlyDictionary<string, string> AgentFolders { get; init; } = AikoEnvironment.NoFolders;
    public string? SecondFolder { get; init; }
    public string SecondName { get; init; } = "";
    public bool SecondSkipped { get; init; }
    public bool Creating { get; init; }
    public string NewName { get; init; } = "";
    public bool? Access { get; init; }
    public bool? Commands { get; init; }
    public IReadOnlyDictionary<int, string> OwnCommands { get; init; } = new Dictionary<int, string>();
    public IReadOnlyList<string> KeptFunctions { get; init; } = [];
    public bool FoldersVisited { get; init; }
    public IReadOnlyList<string> Folders { get; init; } = [];
    public bool RestToSecond { get; init; }
    public bool? Persona { get; init; }
    public int PersonaWhere { get; init; }
    public bool? Office { get; init; }
    public bool? Stats { get; init; }
    public bool AccountsSeen { get; init; }
    public bool PlaceSeen { get; init; }
    public int Place { get; init; }
    public bool RunAtStartup { get; init; }
    public bool CheckUpdates { get; init; }
}

/// The language of the first run (D-616): a person with another language than Windows picks it before
/// the first step, with G or a click, and keeps the answers given so far.
public partial class ChecklistPage
{
    private static readonly AikoLanguage[] Offered = [AikoLanguage.Russian, AikoLanguage.English];

    /// Another language was picked: the window makes the page again with these answers.
    internal event Action<ChecklistAnswers>? LanguagePicked;

    private static int LanguageNow => Strings.Language == StringLanguage.Russian ? 0 : 1;

    private void ShowLanguage()
    {
        var choice = new BracketChoice([Strings.LanguageRussian, Strings.LanguageEnglish], LanguageNow);
        choice.Picked += index => PickLanguage(Offered[index]);
        var name = Widgets.Text(Strings.ChecklistWindowLanguage, "TextSmall", "QuietText", FontWeights.Normal);
        name.Margin = new Thickness(0, 0, 12, 0);
        LanguageHost.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { name, choice } };
    }

    private void SwitchLanguage() => PickLanguage(Offered[1 - LanguageNow]);

    private void PickLanguage(AikoLanguage language)
    {
        SettingsStore.Change(settings => settings with { Language = language });
        LanguageChoice.Apply(language);
        LanguagePicked?.Invoke(Answers());
    }

    internal ChecklistAnswers Answers() => new()
    {
        Opened = _opened,
        FirstName = FirstName.Text,
        AgentFolders = new Dictionary<string, string>(_agentFolders),
        SecondFolder = _secondFolder,
        SecondName = SecondName.Text,
        SecondSkipped = _secondSkipped,
        Creating = _creating,
        NewName = NewName.Text,
        Access = _accessGranted,
        Commands = _commandsWanted,
        OwnCommands = _commandFields.Where(field => field.Value.Custom is not null).ToDictionary(field => field.Key, field => field.Value.Custom!),
        KeptFunctions = [.. _functions.Where(found => found.Off.IsChecked != true).Select(found => found.Function.Name)],
        FoldersVisited = _foldersVisited,
        Folders = [.. _projectFolders],
        RestToSecond = RestToSecond.IsChecked == true,
        Persona = _personaWanted,
        PersonaWhere = _personaSecond ? 1 : Math.Max(0, _meetWhere.Chosen),
        Office = _officeWanted,
        Stats = _statsWanted,
        AccountsSeen = _accountsSeen,
        PlaceSeen = _placeSeen,
        Place = _placeChoice.Chosen,
        RunAtStartup = RunAtStartup.IsChecked == true,
        CheckUpdates = CheckUpdates.IsChecked == true,
    };

    /// A name Aiko gave by itself comes in the new language; a name the person typed stays.
    private void Take(ChecklistAnswers answers)
    {
        if (answers.FirstName.Trim().Length > 0 && !IsPlainName(answers.FirstName))
        {
            FirstName.Text = answers.FirstName;
        }

        if (answers.SecondFolder is { } folder)
        {
            ChooseSecond(folder, answers.SecondName);
            SecondName.Text = answers.SecondName;
        }

        _secondSkipped = answers.SecondSkipped;
        _creating = answers.Creating;
        NewName.Text = answers.NewName;
        CreatePanel.IsOpen = answers.Creating && answers.SecondFolder is null;
        _accessGranted = answers.Access;
        _commandsWanted = answers.Commands;
        _foldersVisited = answers.FoldersVisited;
        _projectFolders.Clear();
        _projectFolders.AddRange(answers.Folders);
        RestToSecond.IsChecked = answers.RestToSecond;
        _personaWanted = answers.Persona;
        _personaSecond = answers.Persona == true && answers.PersonaWhere == 1;
        _meetWhere.Show(answers.PersonaWhere);
        _officeWanted = answers.Office;
        _statsWanted = answers.Stats;
        _accountsSeen = answers.AccountsSeen;
        _placeSeen = answers.PlaceSeen;
        _placeChoice.Show(answers.Place);
        RunAtStartup.IsChecked = answers.RunAtStartup;
        CheckUpdates.IsChecked = answers.CheckUpdates;

        FillCommandFields();
        foreach (var (index, command) in answers.OwnCommands)
        {
            if (_commandFields.TryGetValue(index, out var field))
            {
                field.Custom = command;
                field.Box.Text = command;
            }
        }

        foreach (var found in _functions.Where(found => answers.KeptFunctions.Contains(found.Function.Name)))
        {
            found.Off.IsChecked = false;
        }
    }

    private static bool IsPlainName(string name) =>
        Strings.Table[nameof(Strings.EnvironmentPlainName)] is var (english, russian) && (name.Trim() == english || name.Trim() == russian);
}
