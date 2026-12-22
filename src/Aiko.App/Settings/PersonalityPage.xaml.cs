using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

public partial class PersonalityPage : UserControl, IKeyedPage, IHeadedPage
{
    private static readonly Temperament[] Temperaments = [Temperament.Quiet, Temperament.Normal, Temperament.Bright, Temperament.Musou];

    // A commit Aiko would write for the sample fix. It is English in every language, like any commit.
    private const string SampleCommit = "Round reset countdown to the nearest minute";

    private static readonly Dictionary<string, string> SkillAbout = new()
    {
        ["copy"] = Strings.SkillAikoCopy,
        ["interface"] = Strings.SkillAikoInterface,
        ["release-gate"] = Strings.SkillAikoReleaseGate,
        ["docs-hygiene"] = Strings.SkillAikoDocsHygiene,
        ["playtest"] = Strings.SkillAikoPlaytest,
        ["polishing"] = Strings.SkillAikoPolishing,
        ["blender-to-unity"] = Strings.SkillAikoBlenderToUnity,
        ["texturing"] = Strings.SkillAikoTexturing,
        ["glb-for-web"] = Strings.SkillAikoGlbForWeb,
        ["palette"] = Strings.SkillAikoPalette,
        ["gamedesign-research"] = Strings.SkillAikoGamedesignResearch,
        ["balance"] = Strings.SkillAikoBalance,
        ["calendar"] = Strings.SkillAikoCalendar,
        ["drive"] = Strings.SkillAikoDrive,
        ["envoy"] = Strings.SkillAikoEnvoy,
        ["roadmap"] = Strings.SkillAikoRoadmap,
        ["pulse"] = Strings.SkillAikoPulse,
        ["work-cycle"] = Strings.SkillAikoWorkCycle,
        ["git-flow"] = Strings.SkillAikoGitFlow,
        ["research"] = Strings.SkillAikoResearch,
    };

    private readonly EnvironmentsEditor _editor;

    private readonly List<EnvironmentRow> _environmentRows = [];
    private readonly ChibiFace _face = new(32);

    private PersonaSettings _persona = SettingsStore.LoadPersona();

    /// Setting the controls raises their own events, and those events save.
    private bool _filling;

    public PersonalityPage(EnvironmentsEditor editor)
    {
        InitializeComponent();
        _editor = editor;
        SampleCommitLine.Text = SampleCommit;
        FaceHost.Content = _face;
        MemoryHost.Content = new MemoryBlock(Keys);

        // The same word in every language, with a plain gloss after it (D-421).
        var temperament = new BracketChoice(
            [Strings.TemperamentQuiet, Strings.TemperamentNormal, Strings.TemperamentBright, Strings.TemperamentMusou],
            Math.Max(0, Array.IndexOf(Temperaments, _persona.Temperament)))
        { TakesKeyboard = true };
        temperament.Picked += at => PickTemperament(Temperaments[at]);
        TemperamentChoice.Content = temperament;

        ShowTemperament();
        FillSkills();
        FillEnvironments();
        _editor.Changed += OnEnvironmentsChanged;
    }

    public PageKeys Keys { get; } = new();

    Head IHeadedPage.Head => Heading;

    /// Raised after a change to persona.json was saved. Switches per environment go through the
    /// editor, which says so itself.
    public event Action? Saved;

    public void Leave() => _editor.Changed -= OnEnvironmentsChanged;

    // ---- where Aiko is on ----

    private sealed record EnvironmentRow(string Name, CheckBox Tick, RevealPanel Warning, string? OwnStyle);

    /// One switch per environment. It turns on all of Aiko there: her character, her skills and
    /// her memory are parts of one thing and are not switched apart (D-285).
    private void FillEnvironments()
    {
        EnvironmentRows.Children.Clear();
        _environmentRows.Clear();

        _filling = true;
        foreach (var environment in SettingsPanel.Ordered(_editor.Current))
        {
            EnvironmentRows.Children.Add(EnvironmentRowFor(environment));
        }
        _filling = false;

        ShowSwitchState();
    }

    private CheckBox EnvironmentRowFor(AikoEnvironment environment)
    {
        var folder = environment.ConfigDirectories[0];
        var title = new TextBlock { TextWrapping = TextWrapping.Wrap };
        title.Inlines.Add(new Run(environment.Name));
        var plan = ClaudeAccounts.Read(folder).PlanLabel;
        if (plan.Length > 0)
        {
            title.Inlines.Add(new Run(" · " + plan) { Foreground = Tokens.Brush("QuietText") });
        }

        // A screen reader hears the environment, because the name shares its place with the plan.
        var toggle = new CheckBox { Style = (Style)FindResource("PageTick"), Content = title, IsChecked = environment.Persona };
        System.Windows.Automation.AutomationProperties.SetName(toggle, environment.Name);
        toggle.Checked += (_, _) => SetPersona(environment.Name, true);
        toggle.Unchecked += (_, _) => SetPersona(environment.Name, false);

        var ownStyle = OwnOutputStyle(folder);
        var warning = new RevealPanel
        {
            Child = new TextBlock
            {
                Text = string.Format(Strings.PersonaOwnStyle, ownStyle),
                Style = (Style)FindResource("RowHint"),
                Foreground = Tokens.Brush("Caution"),
            },
        };
        Ticks.SetWhat(toggle, warning);

        _environmentRows.Add(new EnvironmentRow(environment.Name, toggle, warning, ownStyle));

        return toggle;
    }

    private void SetPersona(string environment, bool on)
    {
        if (_filling)
        {
            return;
        }

        _editor.Commit(EnvironmentEdits.SetPersona(_editor.Current, environment, on), on ? "turned Aiko on" : "turned Aiko off");

        // The lines under the switches say what the memory does, so whoever turned her on here
        // has been told and is not shown this page again on the next start.
        if (on)
        {
            var app = SettingsStore.Load();
            if (!app.MemoryShown)
            {
                SettingsStore.Change(settings => settings with { MemoryShown = true });
            }
        }
    }

    private void OnEnvironmentsChanged()
    {
        var environments = SettingsPanel.Ordered(_editor.Current).ToList();
        if (!environments.Select(e => e.Name).SequenceEqual(_environmentRows.Select(r => r.Name)))
        {
            FillEnvironments();
            return;
        }

        // The same rows: only the switches move, so the one just flipped keeps its motion.
        _filling = true;
        foreach (var (row, environment) in _environmentRows.Zip(environments))
        {
            row.Tick.IsChecked = environment.Persona;
        }
        _filling = false;

        ShowSwitchState();
    }

    /// The warning under a switch, and whether the list of skills is about something that is on
    /// anywhere.
    private void ShowSwitchState()
    {
        foreach (var row in _environmentRows)
        {
            row.Warning.IsOpen = row.Tick.IsChecked == true && row.OwnStyle is not null;
        }

        SkillBlock.Opacity = _editor.Current.Environments.Any(e => e.Persona) ? 1 : Tokens.Get<double>("OffOpacity");
    }

    /// Read once when the page opens: the person changes it in their own settings.json, not here.
    private static string? OwnOutputStyle(string folder)
    {
        try
        {
            var path = ClaudeSettingsFile.PathIn(folder);
            return File.Exists(path) ? SettingsJsonPatch.UserOutputStyle(File.ReadAllText(path)) : null;
        }
        catch (Exception unreadable) when (unreadable is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // ---- temperament ----

    private void PickTemperament(Temperament temperament)
    {
        SavePersona(_persona with { Temperament = temperament });
        ShowTemperament();
        _face.Change();

        // The persona text changed, so installed plugins take it for the next session.
        PluginSync.PersonaChanged();
    }

    private void ShowTemperament()
    {
        var temperament = _persona.Temperament;
        TemperamentAbout.Text = temperament switch
        {
            Temperament.Quiet => Strings.TemperamentQuietAbout,
            Temperament.Bright => Strings.TemperamentBrightAbout,
            Temperament.Musou => Strings.TemperamentMusouAbout,
            _ => Strings.TemperamentNormalAbout,
        };

        var (open, body, close) = temperament switch
        {
            Temperament.Quiet => ("", Strings.SampleBody, Strings.SampleCloseQuiet),
            Temperament.Bright => (Strings.SampleOpenBright, Strings.SampleBodyBright, Strings.SampleCloseBright),
            Temperament.Musou => (Strings.SampleOpenMusou, Strings.SampleBody + Strings.SampleBodyMusouTail, Strings.SampleCloseMusou),
            _ => (Strings.SampleOpenNormal, Strings.SampleBody, Strings.SampleCloseNormal),
        };

        ReplyOpen.Text = open;
        ReplyOpen.Visibility = open.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ReplyBody.Text = body;
        ReplyClose.Text = close;
    }

    // ---- skills ----

    /// The skills themselves. They are one plugin in Claude Code and come and go together
    /// (D-237), in every environment where Aiko is on (D-285).
    private void FillSkills()
    {
        SkillGroups.Children.Clear();

        foreach (var group in SkillCatalog.Groups)
        {
            SkillGroups.Children.Add(DomainLabel(group));
            foreach (var skill in group.Skills)
            {
                SkillGroups.Children.Add(SkillRow(skill));
            }
        }

        SkillsTitle.Text = string.Format(Strings.SectionCanDo, SkillCatalog.All.Count);
    }

    /// The domain name and how many skills it has, above its skills.
    private TextBlock DomainLabel(SkillGroup group) => new()
    {
        Text = $"{(group.Domain == SkillDomain.Projects ? Strings.SkillDomainProjects : Strings.SkillDomainGames)} · {group.Skills.Count}",
        Style = (Style)FindResource("RowHint"),
        FontSize = Tokens.Get<double>("TextBody"),
        Margin = new Thickness(0, 14, 0, 4),
    };

    /// The call in ink and what it does.
    private NameLine SkillRow(string skill) => new()
    {
        Margin = new Thickness(0, 4, 0, 4),
        Children =
        {
            new TextBlock { Text = SkillCatalog.Call(skill), Style = (Style)FindResource("RowHint"), Foreground = Tokens.Brush("Ink") },
            new TextBlock { Text = SkillAbout.GetValueOrDefault(skill, ""), Style = (Style)FindResource("QuietHint") },
        },
    };

    private void SavePersona(PersonaSettings next)
    {
        if (_filling || next == _persona)
        {
            return;
        }

        _persona = next;
        SettingsStore.SavePersona(next);
        Saved?.Invoke();
    }
}
