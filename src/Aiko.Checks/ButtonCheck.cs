using System.IO;
using System.Windows;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// --show-button state.txt: a window whose taskbar button goes through its states, four seconds
/// each (D-617, D-673): the face at rest, the signs of the sessions, the faces of events.
/// The name of the state shown is in state.txt, so a script in the sandbox can take a picture of
/// the button as Windows really draws it.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class ButtonCheck
{
    private static readonly TimeSpan Each = TimeSpan.FromSeconds(4);

    public static void Run(string statePath)
    {
        var application = AppLook.Install(new Application());
        var window = new Window { Title = "Aiko", Width = 480, Height = 360, Content = new System.Windows.Controls.Border() };
        var button = new TaskbarButton(window);
        var calm = new FaceNow(AikoFace.Fresh, IsMoment: false);
        (string Name, SessionBadge Badge, FaceNow Face)[] states =
        [
            ("rest", SessionBadge.None, calm),
            ("tired", SessionBadge.None, new(AikoFace.Tired, IsMoment: false)),
            ("waiting", new(BadgeKind.Waiting, 2), calm),
            ("stopped", new(BadgeKind.Stopped, 3), calm),
            ("done", new(BadgeKind.Done, 1), calm),
            ("face", SessionBadge.None, new(AikoFace.Done, IsMoment: true)),
            ("facewaiting", new(BadgeKind.Waiting, 2), new(AikoFace.Waiting, IsMoment: true)),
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
