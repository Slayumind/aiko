import AikoKit
import AppKit

/// What a person can pick in the menu of the icon. The names are those of TrayCommand on Windows.
/// Windows has one more, None, for a menu closed with nothing picked: there the menu answers with
/// a value, and here a closed menu simply calls nobody.
enum TrayCommand {
    case open
    case settings
    case exit
}

/// The menu under a right click on the menu bar icon. It builds the menu and says what was picked;
/// what each command does is the shell's business. The twin of TrayMenu.cs.
@MainActor
final class MenuBarMenu: NSObject {
    private var picked: ((TrayCommand) -> Void)?

    func build(picked: @escaping (TrayCommand) -> Void) -> NSMenu {
        self.picked = picked

        let menu = NSMenu()
        menu.autoenablesItems = false

        add(menu, Strings.menuOpen, #selector(onOpen))
        add(menu, Strings.settings, #selector(onSettings))
        menu.addItem(.separator())
        add(menu, Strings.quitAiko, #selector(onQuit))
        return menu
    }

    private func add(_ menu: NSMenu, _ title: String, _ action: Selector) {
        let item = NSMenuItem(title: title, action: action, keyEquivalent: "")
        item.target = self
        item.isEnabled = true
        menu.addItem(item)
    }

    @objc private func onOpen() { picked?(.open) }
    @objc private func onSettings() { picked?(.settings) }
    @objc private func onQuit() { picked?(.exit) }
}
