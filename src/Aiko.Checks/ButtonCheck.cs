using System.IO;
using System.Windows;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// --show-button state.txt: a window whose taskbar button goes through its states, four seconds
/// each (D-617): the rings, two environments, limits, no data, the signs of the sessions, the faces.
/// The name of the state shown is in state.txt, so a script in the sandbox can take a picture of
/// the button as Windows really draws it.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class ButtonCheck
{
    private static readonly TimeSpan Each = TimeSpan.FromSeconds(4);

    public static void Run(string statePath)
    {
        var application = AppLook.Install(new Application());
        (CardRow? Ring, CardRow? Dot) rows = (null, null);
        var window = new Window { Title = "Aiko", Width = 480, Height = 360, Content = new System.Windows.Controls.Border() };
        var button = new TaskbarButton(window, () => rows);
        var second = IconSheet.Row(30, LimitTone.Normal);
        (string Name, int? Ring, CardRow? Dot, SessionBadge Badge, AikoFace? Face)[] states =
        [
            ("nodata", null, null, SessionBadge.None, null),
            ("one", 42, null, SessionBadge.None, null),
            ("two", 42, second, SessionBadge.None, null),
            ("limits", 82, IconSheet.Row(95, LimitTone.Critical), SessionBadge.None, null),
            ("waiting", 42, second, new(BadgeKind.Waiting, 2), null),
            ("stopped", 42, second, new(BadgeKind.Stopped, 3), null),
            ("done", 42, second, new(BadgeKind.Done, 1), null),
            ("face", 42, second, SessionBadge.None, AikoFace.Done),
            ("facewaiting", 42, second, new(BadgeKind.Waiting, 2), AikoFace.Waiting),
        ];

        var at = 0;
        void Next()
        {
            if (at == states.Length)
            {
                File.WriteAllText(statePath, "end");
                window.Close();
                return;
            }

            var state = states[at++];
            rows = (state.Ring is { } percent ? IconSheet.Row(percent, percent < 75 ? LimitTone.Normal : LimitTone.Caution) : null, state.Dot);
            button.Update();
            button.ShowBadge(state.Badge);
            button.ShowFace(state.Face);
            File.WriteAllText(statePath, state.Name);
        }

        var clock = new DispatcherTimer { Interval = Each };
        clock.Tick += (_, _) => Next();
        window.ContentRendered += (_, _) =>
        {
            Next();
            clock.Start();
        };
        application.Run(window);
    }
}
