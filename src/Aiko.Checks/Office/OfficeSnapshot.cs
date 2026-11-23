using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --snapshot-office out.png <office folder> <page> [deck] [width] [height] [other office]: one screen of the Office
/// drawn from the files of an Office folder, the way the window shows it. Nothing is written to the
/// folder: the screen only reads. Pages: Decks, Deck, Focus, Roadmap, Archive.
static class OfficeSnapshot
{
    public static int Run(string[] args)
    {
        if (args is not [_, var path, var folder, var pageName, ..] || !Enum.TryParse<OfficePage>(pageName, ignoreCase: true, out var page))
        {
            Log.Write("--snapshot-office: out.png <office folder> <Decks | Deck | Focus | Roadmap | Archive> [deck] [width] [height] [other office folder]");
            return 1;
        }

        _ = Tips.Install(new Application());
        var deck = args.Length > 4 && args[4] != "-" ? args[4] : null;
        var width = args.Length > 5 && double.TryParse(args[5], out var w) ? w : 1200;
        var height = args.Length > 6 && double.TryParse(args[6], out var h) ? h : 760;

        // The Office of the other environment, for the count of both on Focus: given, or none. The
        // snapshot never reads the settings of this computer.
        var other = args.Length > 7 && args[7] != "-" ? args[7] : null;
        OfficeFocusView.OtherOffices = _ => other is null ? [] : [other];

        var environment = new AikoEnvironment("Snapshot", ["snapshot"]) { OfficeFolder = folder };
        var scene = new OfficeScene(new OfficeStore(environment, Dispatcher.CurrentDispatcher), new OfficePlace(page, deck));
        var frame = new Border { Width = width, Height = height, Child = scene };
        if (page == OfficePage.Decks && deck is not null && deck.StartsWith("+new", StringComparison.Ordinal))
        {
            OpenNewDeck(frame, deck);
        }

        Snapshot.Write(frame, path, scale: 1);
        scene.Leave();
        return 0;
    }

    /// The deck "+new" draws the register with the panel "New deck" open. "+new=Q" also types Q as
    /// the name and presses Create, to see the words of a refusal. Use it only with a name the core
    /// refuses: a good name makes the deck in the folder.
    private static void OpenNewDeck(FrameworkElement frame, string deck)
    {
        frame.Measure(new Size(frame.Width, frame.Height));
        frame.Arrange(new Rect(0, 0, frame.Width, frame.Height));
        frame.UpdateLayout();
        Find<Button>(frame, b => Equals(b.ToolTip, Strings.OfficeNewDeck))?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        frame.UpdateLayout();
        if (deck.Split('=', 2) is [_, var name])
        {
            if (Find<TextBox>(frame, _ => true) is { } field)
            {
                field.Text = name;
            }

            DependencyObject? create = Find<TextBlock>(frame, t => t.Text == Strings.OfficeNewDeckCreate);
            while (create is not null and not Button)
            {
                create = VisualTreeHelper.GetParent(create);
            }

            (create as Button)?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            frame.UpdateLayout();
        }
    }

    private static T? Find<T>(DependencyObject root, Func<T, bool> wanted)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found && wanted(found))
            {
                return found;
            }

            if (Find(child, wanted) is { } deeper)
            {
                return deeper;
            }
        }

        return null;
    }
}
