// Made by tools/strings.py from tools/strings.json. Do not edit by hand: run the script.

import Foundation

/// The two languages Aiko has words for. The setting also has "follow the system", which is
/// turned into one of these before the app asks for a word.
public enum StringLanguage: Sendable, Equatable {
    case english
    case russian
}

/// Every word Aiko says, in the language the user chose. One property per string, so a key that
/// does not exist is a build error and not a blank label somebody finds months later.
///
/// The table is the twin of Strings.cs in Aiko.Core on Windows.
public enum Strings {
    /// Set at startup and again when the language changes. The lock is there because the bridge
    /// and the app may ask from another thread, not because the value changes often.
    nonisolated(unsafe) private static var chosen = StringLanguage.english
    private static let lock = NSLock()

    public static var language: StringLanguage {
        get { lock.lock(); defer { lock.unlock() }; return chosen }
        set { lock.lock(); defer { lock.unlock() }; chosen = newValue }
    }

    public static func get(_ key: String) -> String {
        guard let pair = table[key] else { return key }
        return language == .russian ? pair.russian : pair.english
    }

    /// Fills {0}, {1} and so on, the way string.Format does on Windows. The texts are shared, so
    /// the placeholders have to be read the same way on both systems.
    public static func format(_ text: String, _ arguments: CustomStringConvertible...) -> String {
        var filled = text
        for (index, argument) in arguments.enumerated() {
            filled = filled.replacingOccurrences(of: "{\(index)}", with: argument.description)
        }
        return filled
    }

    public static let table: [String: (english: String, russian: String)] = [
        "IconsCredit": ("Uicons by Flaticon", "Uicons by Flaticon"),
        "SwitchOff": ("Off", "Выкл"),
        "SwitchOn": ("On", "Вкл"),
        "CardSession": ("5 hours", "5 часов"),
        "CardWeek": ("Week", "Неделя"),
        "CardModelWeek": ("{0} · week", "{0} · неделя"),
        "CardPercent": ("{0}%", "{0}%"),
        "CardResets": ("resets in {0}", "сброс через {0}"),
        "CardJustReset": ("just reset", "сброс только что"),
        "CardLastsUntilReset": ("lasts until reset", "хватит до сброса"),
        "CardAtThisPace": ("~{0} at this pace", "хватит на ~{0}"),
        "CardToneCaution": ("running low", "на исходе"),
        "CardToneCritical": ("almost gone", "почти не осталось"),
        "CardNoDataYet": ("no data yet", "данных пока нет"),
        "CardLastSeen": ("as of {0}", "данные на {0}"),
        "CardUpdated": ("updated {0}", "обновлено в {0}"),
        "CardNoDataNote": ("Open Claude Code. Limits show up after its first answer.", "Открой Claude Code. Лимиты появятся после первого ответа."),
        "CardNoAccessNote": ("Aiko can't see the limits of this environment yet. You can turn on access in settings.", "Aiko пока не видит лимиты этой среды. Доступ включается в настройках."),
        "SpanDaysHours": ("{0}d {1}h", "{0}д {1}ч"),
        "SpanHoursMinutes": ("{0}h {1}m", "{0}ч {1}м"),
        "SpanMinutes": ("{0}m", "{0}м"),
        "SpanUnderMinute": ("<1m", "<1м"),
        "TrayOpenClaudeCode": ("open Claude Code", "открой Claude Code"),
        "TrayLastSeen": ("as of {0}", "данные на {0}"),
        "TrayUpdateOut": ("Aiko {0} is out", "вышла Aiko {0}"),
        "MenuShowInRing": ("Show {0} in the ring", "Показать в кольце: {0}"),
        "MenuOpen": ("Open", "Открыть"),
        "Settings": ("Settings", "Настройки"),
        "SettingsCloseTip": ("Close settings · {key:back}", "Закрыть настройки · {key:back}"),
        "QuitAiko": ("Quit Aiko", "Выйти из Aiko"),
        "CheckUpdatesToggle": ("Check for updates", "Проверять обновления"),
        "SectionWhenClosed": ("when the window is closed", "когда окно закрыто"),
        "SectionStartupAndUpdates": ("startup and updates", "запуск и обновления"),
        "SectionLanguage": ("language", "язык"),
        "DirectMode": ("Direct mode", "Прямой режим"),
        "DirectModeWhat": ("In direct mode, Aiko asks Anthropic for your limits itself. That needs the token Claude Code keeps on this computer: Aiko reads it before each request and never saves it. Turn it on if you work in the IDE panel or in Claude Desktop, where there's no status line.", "В прямом режиме Aiko спрашивает лимиты у Anthropic сама. Для этого нужен токен, который Claude Code хранит на этом компьютере: Aiko читает его перед каждым запросом и нигде не сохраняет. Включи, если работаешь в панели IDE или в Claude Desktop — там строки состояния нет."),
        "DirectModeMac": ("Direct mode is on Windows only. On macOS Claude Code keeps the token in the Keychain, and Aiko does not read it, so the IDE panel and Claude Desktop stay without numbers here.", "Прямой режим есть только на Windows. На macOS Claude Code держит токен в Связке ключей, а Aiko её не читает, поэтому панель IDE и Claude Desktop здесь остаются без цифр."),
        "DirectModeAsk": ("If it's a work account, ask whoever manages it first.", "Если аккаунт рабочий, сначала спроси того, кто им управляет."),
        "AccessOk": ("Claude Code sends its limits to Aiko.", "Claude Code передаёт лимиты в Aiko."),
        "AccessMissingOne": ("One environment doesn't send its limits yet.", "Одна среда пока не передаёт лимиты."),
        "AccessMissingMany": ("{0} environments don't send their limits yet.", "Сред, которые пока не передают лимиты: {0}."),
        "AccessCheck": ("Check access", "Проверить доступ"),
        "AccessSetUp": ("Set it up", "Настроить"),
        "AccessNoBridge": ("Aiko can't find its bridge program, so nothing changed.", "Aiko не нашла свою программу-посредник, поэтому ничего не изменилось."),
        "PlaceTray": ("Tray", "Трей"),
        "PlaceIsland": ("Island", "Остров"),
        "PlaceMenuBar": ("Menu bar", "Строка меню"),
        "HideIslandInFullScreen": ("Hide the island in full screen", "Прятать остров в полноэкранных окнах"),
        "StartWithWindows": ("Start with Windows", "Запускать вместе с Windows"),
        "OpenTerminalAtStartup": ("Open the terminal window too", "Открывать и окно терминалов"),
        "StartAtLogin": ("Start at login", "Запускать при входе"),
        "CheckUpdatesWhat": ("Once a day Aiko asks slayumind.org for the latest version. The files come from GitHub, and Aiko checks their signature before it replaces anything.", "Раз в сутки Aiko спрашивает у slayumind.org последнюю версию. Файлы приходят с GitHub, и Aiko проверяет их подпись, прежде чем что-то заменить."),
        "CheckNow": ("Check for updates", "Проверить обновления"),
        "OpenDownloadPage": ("Open download page", "Открыть страницу загрузки"),
        "UpdateAsking": ("Aiko is asking slayumind.org…", "Aiko спрашивает slayumind.org…"),
        "UpdateAvailable": ("Aiko {0} is out", "Вышла Aiko {0}"),
        "UpdateLatest": ("The latest version is installed", "Установлена последняя версия"),
        "UpdateThisVersion": ("Aiko {0}", "Aiko {0}"),
        "UpdateCheckedAt": ("Aiko {0} · checked at {1}", "Aiko {0} · проверено в {1}"),
        "UpdateNow": ("now {0}", "сейчас {0}"),
        "UpdateReadyDetail": ("it starts after a restart", "встанет после перезапуска"),
        "UpdateFailed": ("Couldn't check. Try again in a few minutes.", "Проверить не получилось. Попробуй через несколько минут."),
        "UpdateInstallNow": ("Install {0}", "Установить {0}"),
        "UpdateDownloading": ("Downloading {0}", "Скачивается {0}"),
        "UpdateReady": ("Aiko {0} is ready", "Aiko {0} готова"),
        "UpdateRestartNow": ("Restart Aiko", "Перезапустить Aiko"),
        "UpdateNotInstalled": ("This copy wasn't put here by the installer, so Aiko can't replace it. Use the download page.", "Эту копию поставил не установщик, поэтому Aiko не может её заменить. Открой страницу загрузки."),
        "UpdateDownloadFailed": ("The download didn't finish. Nothing was installed.", "Скачать не удалось. Ничего не установлено."),
        "UpdateNoKeyYet": ("This build has no update key yet, so it can't install updates. Use the download page.", "В этой сборке ещё нет ключа проверки, поэтому обновления она не ставит. Открой страницу загрузки."),
        "UpdateBadSignature": ("The release didn't pass the signature check. Nothing was installed.", "Релиз не прошёл проверку подписи. Ничего не установлено."),
        "UpdateBadFile": ("The downloaded file doesn't match the release list. Nothing was installed.", "Скачанный файл не совпадает со списком релиза. Ничего не установлено."),
        "LanguageSystem": ("System", "Системный"),
        "LanguageEnglish": ("English", "English"),
        "LanguageRussian": ("Русский", "Русский"),
        "CopyDiagnostics": ("Copy diagnostics", "Скопировать диагностику"),
        "EnvironmentPlainName": ("Main", "Основная"),
        "WizardStepAccess": ("Access to the limits", "Доступ к лимитам"),
        "WizardStepWhere": ("Where to show Aiko", "Где показывать Aiko"),
        "NotNow": ("Not now", "Не сейчас"),
        "Finish": ("Finish", "Готово"),
        "StepBack": ("Back", "Назад"),
        "StepNext": ("Next", "Дальше"),
        "WizardAccessExplain": ("Claude Code sends its limits to a status line. Aiko adds one line to the settings file of each environment. If you already have a status line, Aiko runs it and shows what it prints.", "Claude Code отдаёт лимиты строке состояния. Aiko добавит одну строку в файл настроек каждой среды. Если у тебя уже есть своя строка состояния, Aiko запустит её и покажет её вывод."),
        "WizardTheLine": ("the line Aiko adds", "строка, которую добавит Aiko"),
        "WizardTheFiles": ("files Aiko changes", "файлы, которые изменятся"),
        "WizardBackupNote": ("Aiko keeps a copy of each file next to it. Removing Aiko puts everything back.", "Aiko сохранит копию каждого файла рядом с ним. Удалишь Aiko — всё вернётся как было."),
        "WizardBridgeNotFound": ("Aiko can't find its bridge program.", "Aiko не нашла свою программу-посредник."),
        "WizardUpdatesVersion": ("Once a day, Aiko asks slayumind.org for the latest version.", "Раз в сутки Aiko спрашивает у slayumind.org свежую версию."),
        "WizardUpdatesCount": ("With statistics on, the same request says that one copy of Aiko ran today.", "С включённой статистикой вместе с вопросом уходит, что одна копия сегодня работала."),
        "WizardDoneTray": ("Close the window and Aiko stays in the menu bar while the sessions keep working. A click on the icon brings the window back.", "Закроешь окно — Aiko останется в строке меню, а сессии продолжат работу. Щелчок по значку вернёт окно."),
        "WizardDoneOverflow": ("Windows 11 hides the icons of new apps under the arrow by the clock. Drag Aiko onto the taskbar to keep the limit rings in sight.", "Windows 11 прячет значки новых приложений под стрелку у часов. Перетащи Aiko на панель задач, чтобы кольца лимитов было видно всегда."),
        "WizardDoneWindowIsland": ("Close the window and Aiko becomes an island at the top of the screen while the agents keep working. Drag it to any edge.", "Закроешь окно — Aiko встанет островом вверху экрана, а агенты продолжат работу. Перетащи её к любому краю."),
        "WizardSummaryTitle": ("On Finish, Aiko", "По «Готово» Aiko"),
        "WizardSummaryAccess": ("adds the limits line to Claude Code in {0}", "добавит строку лимитов в Claude Code: {0}"),
        "WizardSummaryCommands": ("puts the commands {0} into PATH", "положит команды {0} в PATH"),
        "WizardSummaryFolders": ("binds project folders to {1} ({0})", "привяжет папки проектов к среде «{1}» ({0})"),
        "WizardSummaryPersona": ("turns the personality on in {0}", "включит личность в среде «{0}»"),
        "WizardSummaryOffice": ("sets up the Office in {0}", "заведёт Офис в средах {0}"),
        "WizardDoneMenuBarRoom": ("A full menu bar hides the icons furthest from the clock. Close a menu bar app if Aiko doesn't fit.", "В переполненной строке меню macOS прячет значки, которые дальше от часов. Если Aiko не помещается, закрой лишнее приложение."),
        "WizardDoneFirstNumbers": ("The first numbers arrive after your next answer from Claude Code. Until then, the ring is dashed.", "Первые цифры придут после следующего ответа Claude Code. До этого кольцо пунктирное."),
        "WizardDoneNoAccess": ("Aiko can't see your limits yet. You can turn on access at any time on the General page.", "Aiko пока не видит лимиты. Доступ можно включить в любой момент на странице «Общее»."),
        "SettingsWriteFailed": ("Aiko couldn't write the Claude Code settings file. Try again.", "Aiko не смогла записать файл настроек Claude Code. Попробуй ещё раз."),
        "SettingsBridgeUnknown": ("Aiko can't find its bridge program.", "Aiko не нашла свою программу-посредник."),
        "ChecklistTitle": ("Set up Aiko", "Настройка Aiko"),
        "WizardWelcome": ("Aiko is a window for your Claude Code sessions. An environment is one Claude account with its own project folders.", "Aiko — окно для твоих сессий Claude Code. Среда — это один аккаунт Claude со своими папками проектов."),
        "ChecklistCount": ("{0} of {1} done", "готово {0} из {1}"),
        "GroupFirst": ("environment 1", "среда 1"),
        "GroupSecond": ("environment 2", "среда 2"),
        "GroupShared": ("shared", "общее"),
        "ItemInstall": ("Install Claude Code", "Установить Claude Code"),
        "ItemAccount": ("Account", "Аккаунт"),
        "ItemSecond": ("Pick or create", "Выбрать или создать"),
        "ItemCommands": ("Launch commands", "Команды запуска"),
        "ItemFolders": ("Project folders", "Папки проектов"),
        "StateInstalled": ("installed", "установлен"),
        "StateWaiting": ("waiting", "ждём"),
        "StateAfterInstall": ("after install", "после установки"),
        "StateAfterSignIn": ("after sign-in", "после входа"),
        "StateAfterSecond": ("after environment 2", "после второй среды"),
        "StateOptional": ("optional", "по желанию"),
        "StateLater": ("later", "позже"),
        "StateConnected": ("connected", "подключён"),
        "StateSignInNeeded": ("sign in needed", "нужно войти"),
        "StateAdded": ("added", "добавлена"),
        "StateBound": ("{0} bound", "привязано: {0}"),
        "StateTray": ("tray", "трей"),
        "StateIsland": ("island", "остров"),
        "StateMenuBar": ("menu bar", "строка меню"),
        "Copied": ("Copied", "Скопировано"),
        "Later": ("Later", "Позже"),
        "InstallFound": ("Claude Code is already on this computer.", "Claude Code уже есть на этом компьютере."),
        "InstallLeadSessions": ("Claude Code is not on this computer yet. The sessions in Aiko are Claude Code, so it comes first.", "Claude Code на этом компьютере пока нет. Сессии в Aiko — это он, поэтому начнём с него."),
        "InstallRun": ("Install Claude Code", "Установить Claude Code"),
        "InstallCopy": ("Copy the command", "Скопировать команду"),
        "InstallHowButton": ("The button opens PowerShell with the command {0}. Aiko notices when the install is over.", "Кнопка откроет PowerShell с командой {0}. Aiko заметит, когда установка закончится."),
        "InstallHowButtonMac": ("The button opens Terminal with the command {0}. Aiko notices when the install is over.", "Кнопка откроет Терминал с командой {0}. Aiko заметит, когда установка закончится."),
        "InstallFailedLead": ("Didn't work? ", "Не вышло — "),
        "InstallFailedLink": ("the Claude Code install page", "страница установки Claude Code"),
        "InstallHow": ("Open PowerShell, paste the command and press Enter. Aiko notices when it's done.", "Открой PowerShell, вставь команду и нажми Enter. Aiko заметит, когда установка закончится."),
        "WaitInstall": ("Waiting for Claude Code…", "Ждём Claude Code…"),
        "Env1Lead": ("Environment 1 is the .claude folder. VS Code and Claude Desktop use it too.", "Среда 1 — это папка .claude. Ею же пользуются VS Code и Claude Desktop."),
        "Env1Empty": ("This folder has no account yet.", "В этой папке ещё нет аккаунта."),
        "Env1Found": ("This folder already has an account.", "В этой папке уже есть аккаунт."),
        "SignIn": ("Sign in", "Войти"),
        "LoginHow": ("Aiko opened Claude Code in a new window. Sign in there, and Aiko moves on by itself.", "Aiko открыла Claude Code в новом окне. Войди там — дальше Aiko всё сделает сама."),
        "LoginNever": ("Aiko never sees a password or a token, only that the account is connected.", "Aiko не видит ни пароля, ни токена — только то, что аккаунт подключён."),
        "NameInAiko": ("name in Aiko", "имя в Aiko"),
        "PlanLabel": ("Plan", "План"),
        "Env2LeadFound": ("Aiko found more Claude Code folders. Pick the one for your second environment, or create a new one.", "Aiko нашла ещё папки Claude Code. Выбери ту, что станет второй средой, или создай новую."),
        "Env2LeadNew": ("The second environment is a separate folder with its own account. Name it and Aiko creates the folder.", "Вторая среда — отдельная папка со своим аккаунтом. Назови её, и Aiko создаст папку."),
        "Env2Later": ("One environment is enough to see limits. You can add a second one later.", "Чтобы видеть лимиты, хватит одной среды. Вторую можно добавить позже."),
        "CreateNew": ("Create a new one", "Создать новую"),
        "CreateSignIn": ("Create and sign in", "Создать и войти"),
        "NameExample": ("For example, Personal", "Например, Personal"),
        "LastSession": ("last session {0}", "последняя сессия {0}"),
        "FolderIs": ("Folder: {0}", "Папка: {0}"),
        "AccessAdd": ("Add the line", "Добавить строку"),
        "CmdLead": ("A command starts Claude Code in the right environment. It works in PowerShell, cmd and Git Bash.", "Команда запускает Claude Code сразу под нужной средой. Работает в PowerShell, cmd и Git Bash."),
        "CmdLeadMac": ("A command starts Claude Code in the right environment. It works in Terminal and in any zsh shell.", "Команда запускает Claude Code сразу в нужной среде. Работает в Терминале и в любой оболочке zsh."),
        "CmdFor": ("command · {0}", "команда · {0}"),
        "CmdFollows": ("Follows the environment name.", "Меняется вместе с именем среды."),
        "CmdOwn": ("Your own command: renaming doesn't change it.", "Своя команда: переименование её не трогает."),
        "CmdByName": ("Use the name", "По имени среды"),
        "CmdEmpty": ("Enter a command.", "Впиши команду."),
        "CmdTooLong": ("Up to 40 characters.", "Не длиннее 40 знаков."),
        "CmdBadCharacters": ("Only a–z, 0–9, - and _.", "Только a–z, 0–9, - и _."),
        "CmdReserved": ("claude is the name of Claude Code itself.", "claude — имя самого Claude Code."),
        "CmdTaken": ("The other environment has this command.", "Эта команда уже у другой среды."),
        "FnsLead": ("Your PowerShell profile has functions that switch accounts. They run before Aiko's commands and hide them, so Aiko offers to turn them off.", "В профиле PowerShell есть функции, которые переключают аккаунт. Они срабатывают раньше команд Aiko и перекрывают их, поэтому Aiko предлагает их выключить."),
        "FnRemove": ("Turn off {0}", "Выключить {0}"),
        "FnBackup": ("A copy of the profile stays next to it. Removing Aiko brings the functions back.", "Копия профиля останется рядом. Удалишь Aiko — функции вернутся."),
        "PathNote": ("Aiko puts its folder at the start of PATH so every terminal finds the commands. Restart open terminals and your IDE.", "Aiko поставит свою папку в начало PATH, чтобы команды нашлись в любом терминале. Открытые терминалы и IDE нужно перезапустить."),
        "PathLineMac": ("the line Aiko adds to ~/.zshrc", "строка, которую Aiko добавит в ~/.zshrc"),
        "PathNoteMac": ("macOS puts a folder of your own on PATH only when your shell profile says so, so Aiko adds this line to ~/.zshrc. A copy of the file stays next to it, and removing Aiko takes the line out. Terminals that are already open keep the PATH they started with.", "macOS добавляет твою папку в PATH, только если об этом сказано в профиле оболочки, поэтому Aiko допишет эту строку в ~/.zshrc. Рядом останется копия файла, а при удалении Aiko строка уйдёт. Уже открытые терминалы сохранят прежний PATH."),
        "PathAdd": ("Add to PATH", "Добавить в PATH"),
        "NoCommands": ("No commands", "Без команд"),
        "FoldersLead": ("Bind project folders to {0}. In them and in every folder inside, claude starts {0}.", "Привяжи папки проектов к {0}. В них и во всех вложенных папках claude запустит {0}."),
        "AddProject": ("Add a project folder", "Добавить папку проекта"),
        "PickProject": ("Choose a project folder", "Выбери папку проекта"),
        "NoBinds": ("Nothing is bound yet. You can do it later.", "Пока ничего не привязано. Можно и потом."),
        "ExplicitWins": ("A command beats a binding: {0} in a bound folder starts {1}, and Claude Code reminds you of the binding.", "Команда сильнее привязки: {0} в привязанной папке запустит {1}, а Claude Code напомнит о привязке."),
        "Remove": ("Remove", "Убрать"),
        "DoneCommands": ("Commands: {0}. Open a new terminal to use them.", "Команды: {0}. Они заработают в новом окне терминала."),
        "SetUpEnvironments": ("Set up environments", "Настроить среды"),
        "NavGeneral": ("General", "Общее"),
        "AddSecondEnvironment": ("Add a second environment", "Добавить вторую среду"),
        "Saved": ("Saved", "Сохранено"),
        "ByDefault": ("default", "по умолчанию"),
        "SectionAccount": ("account", "аккаунт"),
        "EmailLabel": ("Email", "Почта"),
        "SignInAgain": ("Sign in again", "Войти заново"),
        "ClaudeOpened": ("Claude Code opened in a new window.", "Claude Code открылся в новом окне."),
        "SectionCommand": ("command", "команда"),
        "CmdShells": ("PowerShell · cmd · Git Bash", "PowerShell · cmd · Git Bash"),
        "CmdShellsMac": ("zsh · bash", "zsh · bash"),
        "CmdKept": ("The command stays the same, since your terminals and scripts know it.", "Команда осталась прежней: терминалы и скрипты её знают."),
        "RenameCommandTo": ("Rename to {0}", "Переименовать в {0}"),
        "NameEmpty": ("Enter a name.", "Впиши имя."),
        "NameTooLong": ("Up to 40 characters.", "Не длиннее 40 знаков."),
        "NameTaken": ("The other environment has this name.", "Это имя уже у другой среды."),
        "SectionBoundFolders": ("bound folders", "привязанные папки"),
        "NoneBound": ("No folders.", "Ни одной папки."),
        "DefaultForRest": ("Every other folder opens here", "Все остальные папки — сюда"),
        "FolderMovedFrom": ("Moved here from {0}", "Перенесена сюда из {0}"),
        "RemoveEnvironment": ("Remove environment", "Удалить среду"),
        "RemoveEnvironmentLine": ("Aiko's line and plugins leave this folder's settings.json, and so do the command {0} and the bindings to {1}.", "Из settings.json этой папки уйдут строка и плагины Aiko, а с ними команда {0} и привязки к {1}."),
        "MoveToRecycleBin": ("And move the folder to the Recycle Bin", "И переместить папку в Корзину"),
        "MoveToTrash": ("And move the folder to the Trash", "И переместить папку в Корзину"),
        "RecycleWhy": ("It holds the Claude Code account, history and memory. You can restore it from the Recycle Bin.", "В ней аккаунт, история и память Claude Code. Вернуть её можно из Корзины."),
        "TrashWhy": ("It holds the Claude Code account, history and memory. You can put it back from the Trash.", "В ней аккаунт, история и память Claude Code. Вернуть её можно из Корзины."),
        "KeepClaude": ("VS Code and Claude Desktop use the .claude folder, so Aiko never removes it.", "Папку .claude используют VS Code и Claude Desktop, поэтому Aiko её не удаляет."),
        "Cancel": ("Cancel", "Отмена"),
        "RemoveConfirm": ("Remove", "Удалить"),
        "EnvironmentRemoved": ("{0} removed.", "{0} удалена."),
        "EnvironmentRemovedToBin": ("{0} removed. The folder is in the Recycle Bin.", "{0} удалена, папка в Корзине."),
        "EnvironmentRemovedToTrash": ("{0} removed. The folder is in the Trash.", "{0} удалена, папка в Корзине."),
        "AddFolder": ("Add a folder", "Добавить папку"),
        "RemoveBinding": ("Remove binding", "Убрать привязку"),
        "FoldersOneEnvironment": ("Bindings matter once you have two environments. Right now every folder runs in {0}.", "Привязка нужна, когда сред две. Сейчас все папки работают в {0}."),
        "FoldersNeedCommands": ("Bindings work through the launch commands, and those aren't set up yet.", "Привязки работают через команды запуска, а они пока не включены."),
        "SectionAccess": ("access to the limits", "доступ к лимитам"),
        "SectionDiagnostics": ("diagnostics", "диагностика"),
        "DiagnosticsWhat": ("Version and settings for a bug report. No tokens and no email addresses.", "Версия и настройки для сообщения об ошибке. Токенов и почты там нет."),
        "DiagnosticsCopied": ("Diagnostics copied.", "Диагностика скопирована."),
        "SetupDone": ("Environments are set up.", "Среды настроены."),
        "Restart": ("Start over", "Начать заново"),
        "RestartWhat": ("Removes the environments from Aiko and opens the checklist right here.", "Убирает среды из Aiko и открывает чек-лист здесь же."),
        "RestartLine": ("Aiko forgets the environments and puts back everything it changed: the lines and plugins in settings.json, the commands {0}, the folder bindings, its folder in PATH and the functions in the PowerShell profile. Accounts and history stay in the folders.", "Aiko забудет среды и вернёт всё, что меняла: строки и плагины в settings.json, команды {0}, привязки папок, свою папку в PATH и функции в профиле PowerShell. Аккаунты и история в папках останутся."),
        "RestartLineMac": ("Aiko forgets the environments and puts back everything it changed: the lines and plugins in settings.json, the commands {0}, the folder bindings and its line in ~/.zshrc. Accounts and history stay in the folders.", "Aiko забудет среды и вернёт всё, что меняла: строки и плагины в settings.json, команды {0}, привязки папок и свою строку в ~/.zshrc. Аккаунты и история в папках останутся."),
        "RestartBin": ("And move {0} to the Recycle Bin", "И переместить {0} в Корзину"),
        "RestartTrash": ("And move {0} to the Trash", "И переместить {0} в Корзину"),
        "RestartKeep": (".claude stays either way.", ".claude остаётся в любом случае."),
        "Delete": ("Remove Aiko", "Удалить Aiko"),
        "DeleteWhat": ("Removes Aiko itself, with everything it set up.", "Убирает саму Aiko и всё, что она настроила."),
        "DeleteLine": ("Aiko puts back everything it changed: the lines and plugins in settings.json, the commands {0}, its folder in PATH and the functions in the PowerShell profile. Then its own folders go, and the uninstaller removes the program.", "Aiko вернёт всё, что меняла: строки и плагины в settings.json, команды {0}, свою папку в PATH и функции в профиле PowerShell. Потом уйдут её папки, а программу снимет деинсталлятор."),
        "DeleteLineMac": ("Aiko puts back everything it changed: the lines and plugins in settings.json, the commands {0} and its line in ~/.zshrc. Then its own folders and the login item go, and the app moves to the Bin.", "Aiko вернёт всё, что меняла: строки и плагины в settings.json, команды {0} и свою строку в ~/.zshrc. Потом уйдут её папки и автозапуск, а программа отправится в Корзину."),
        "DeleteKeep": ("Your accounts and history stay: Aiko never made them.", "Аккаунты и история останутся: Aiko их не создавала."),
        "DeleteKeepMac": ("Your accounts and history stay, and so does the copy of ~/.zshrc Aiko made.", "Аккаунты и история останутся, и копия ~/.zshrc, которую сделала Aiko, тоже."),
        "DeleteWorking": ("Removing Aiko. Claude Code may take a few seconds to answer.", "Убираю Aiko. Claude Code может отвечать несколько секунд."),
        "DeleteAppStays": ("Aiko cannot move itself to the Bin from where it is now. Drag the app there when it quits.", "Aiko не может отправить себя в Корзину из этой папки. Перетащи программу туда, когда она закроется."),
        "DeletePortable": ("This copy was unpacked from a zip, so it has no uninstaller. The folder with Aiko stays, and Aiko opens it for you.", "Эта копия распакована из zip, деинсталлятора у неё нет. Папка с Aiko останется, и Aiko её откроет."),
        "DeleteKeepMemory": ("Keep what Aiko remembers about me", "Сохранить то, что Aiko помнит обо мне"),
        "DeleteMemoryStays": ("One file stays: {0}. When you install Aiko again, it finds the memory there.", "Останется один файл: {0}. Когда поставишь Aiko снова, она найдёт память там."),
        "DeleteMemoryGoes": ("The memory goes with Aiko's folders. It cannot be brought back.", "Память уйдёт вместе с папками Aiko. Вернуть её нельзя."),
        "DeleteKeepOffice": ("Keep the Office", "Сохранить Офис"),
        "DeleteOfficeStays": ("The folders {0} stay: decks, cards, archive and copies. When you install Aiko again, it finds the Office there.", "Останутся папки {0}: колоды, карточки, архив и копии. Когда поставишь Aiko снова, она найдёт Офис там."),
        "DeleteOfficeGoes": ("The folders {0} go too: decks, cards, archive and copies. They cannot be brought back.", "Папки {0} тоже уйдут: колоды, карточки, архив и копии. Вернуть их нельзя."),
        "CardSignInNote": ("Sign in so Aiko can see the limits of this environment.", "Войди, чтобы Aiko видела лимиты этой среды."),
        "StateWorkingNow": ("working now", "сейчас работает"),
        "NavPersonality": ("Personality", "Личность"),
        "NavPersonaOn": ("on: {0}", "включена: {0}"),
        "NavPersonaOff": ("off", "выключена"),
        "NavPrivacy": ("Privacy", "Приватность"),
        "NavPrivacyStatsOn": ("statistics: on", "статистика: включена"),
        "NavPrivacyStatsOff": ("statistics: off", "статистика: выключена"),
        "SectionConnection": ("connection to slayumind.org", "связь с slayumind.org"),
        "SendStatsToggle": ("Send anonymous statistics", "Отправлять анонимную статистику"),
        "SendStatsWhat": ("The same request says that one copy ran today. The author of Aiko sees numbers and nothing else.", "Тем же запросом Aiko сообщает, что одна копия сегодня работала. Автор Aiko видит только числа."),
        "SectionWhatIsSent": ("what is sent", "что отправляется"),
        "SentVersion": ("the version of Aiko: whether updates arrive", "версия Aiko: доходят ли обновления"),
        "SentWindows": ("the version of Windows: what to test first", "версия Windows: что проверять первым"),
        "SentMacOS": ("the version of macOS: what to test first", "версия macOS: что проверять первым"),
        "SentDayId": ("an ID that changes every day", "ID, который меняется каждый день"),
        "SentWeekFlag": ("the first run this week", "первый запуск на этой неделе"),
        "SentMonthFlag": ("the first run this month", "первый запуск в этом месяце"),
        "SentPersona": ("the personality is on in at least one environment", "личность включена хотя бы в одной среде"),
        "NothingSentYet": ("None of this is sent right now.", "Сейчас ничего из этого не отправляется."),
        "SectionNeverSent": ("what never leaves", "что не отправляется никогда"),
        "NeverSentWhat": ("Your name, email, project folders, limits, token, session texts and what the memory holds. The site doesn't read or store the IP address.", "Имя, почта, папки проектов, лимиты, токен, тексты сессий и содержимое памяти. IP-адрес сайт не читает и не хранит."),
        "StatsKeptFor": ("The records are deleted after 90 days.", "Записи удаляются через 90 дней."),
        "ResetInstallId": ("Reset ID", "Сбросить ID"),
        "ResetInstallIdWhat": ("The ID of each day is made from a value kept on this computer. Resetting changes that value too, so past days can't be linked to the days ahead.", "ID каждого дня считается из значения, которое хранится на этом компьютере. Сброс меняет и его: прошлые дни с будущими уже не связать."),
        "ResetInstallIdDone": ("The ID is new.", "ID теперь новый."),
        "OpenPrivacyDoc": ("Open PRIVACY.md", "Открыть PRIVACY.md"),
        "WizardStats": ("Anonymous statistics", "Анонимная статистика"),
        "WizardStatsWhat": ("The author of Aiko doesn't know how many people use it. Once a day Aiko can say that one copy ran and send six values. All six are below.", "Автор Aiko не знает, сколько людей ею пользуется. Раз в сутки Aiko может сообщить, что одна копия работала, и отправить шесть значений. Вот все шесть."),
        "WizardStatsLater": ("You can change this later on the Privacy page.", "Это можно поменять потом на странице «Приватность»."),
        "StatsDecline": ("Don't send", "Не отправлять"),
        "StatsAccept": ("Send", "Отправлять"),
        "StatsStateOn": ("on", "включена"),
        "StatsStateOff": ("off", "выключена"),
        "StatsStateUnset": ("not chosen", "не выбрано"),
        "SectionWhereAikoIsOn": ("where Aiko is on", "где Aiko включена"),
        "AikoOnNote": ("Her character, her skills and her memory come together. Works in new sessions; open sessions finish the way they started.", "Характер, навыки и память включаются вместе. Действует в новых сессиях; открытые доработают как были."),
        "AikoOnWhat": ("The memory updates right in your sessions: Aiko reads your messages in your own Claude Code account, so it takes a little of your limit. In this environment's settings.json she adds one line: a permission for her two memory tools. Turning her off does not erase the memory.", "Память обновляется прямо в твоих сессиях: Aiko читает твои сообщения в твоём же аккаунте Claude Code, поэтому на это уходит немного лимита. В settings.json этой среды она добавляет одну строку — разрешение на два своих инструмента памяти. Выключение память не стирает."),
        "SkillsWhere": ("Skills work in the environments where Aiko is on.", "Навыки работают в тех средах, где Aiko включена."),
        "PersonaOwnStyle": ("While the personality is on, your style {0} doesn't work. Turn it off and it comes back.", "Пока личность включена, твой стиль {0} не работает. Выключишь — вернётся."),
        "SectionTemperament": ("temperament", "темперамент"),
        "TemperamentQuiet": ("Quiet", "Тихий"),
        "TemperamentNormal": ("Normal", "Обычный"),
        "TemperamentBright": ("Bright", "Яркий"),
        "TemperamentMusou": ("無双 · max", "無双 · максимум"),
        "TemperamentQuietAbout": ("Almost no character: one warm line at the end of an answer.", "Почти без характера: одна тёплая фраза в конце ответа."),
        "TemperamentNormalAbout": ("A short interjection at the start, a quick verdict at the end. Japanese words now and then.", "Короткое междометие в начале, оценка в конце. Японские слова — изредка."),
        "TemperamentBrightAbout": ("An interjection in every answer, game metaphors, Japanese words more often.", "Междометие в каждом ответе, игровые метафоры, японские слова чаще."),
        "TemperamentMusouAbout": ("Everything at full. In code, commits, files and errors she still stays quiet.", "Всё на максимум. В коде, коммитах, файлах и ошибках она всё равно молчит."),
        "SectionSampleReply": ("how she'll answer", "так она ответит"),
        "SampleQuestion": ("Why does the reset countdown show 0 minutes?", "Почему отсчёт до сброса показывает 0 минут?"),
        "SampleBody": ("The limits test passed by luck: rounding went down, so a reset at 14:59:30 showed as “in 0m”. I fixed ResetCountdown and added a test for the edge.", "Тест на разбор лимитов проходил случайно: округление шло вниз, и сброс в 14:59:30 показывался как «через 0м». Поправила ResetCountdown и добавила тест на край."),
        "SampleBodyBright": ("The limits test passed by luck: rounding went down, so a reset at 14:59:30 hid behind “in 0m”, like a mimic chest in Dark Souls. I fixed ResetCountdown and added a test for the edge.", "Тест на разбор лимитов проходил случайно: округление шло вниз, и сброс в 14:59:30 прятался за «через 0м», как мимик-сундук в Dark Souls. Поправила ResetCountdown и добавила тест на край."),
        "SampleBodyMusouTail": (" Parried it, like in Elden Ring.", " Парировала его, как в Elden Ring."),
        "SampleOpenNormal": ("(^_^) えへへ, got it.", "(^_^) えへへ, поймала."),
        "SampleOpenBright": ("(^▽^) やった, got it!", "(^▽^) やった, поймала!"),
        "SampleOpenMusou": ("(^▽^) やった〜! すごい, what a sneaky one!", "(^▽^) やった〜! すごい, какой хитрый!"),
        "SampleCloseQuiet": ("A rare bug. It was nice to find.", "Редкий баг, приятно было найти."),
        "SampleCloseNormal": ("In my own game I'd have hunted a bug like this for half a day.", "Такой баг я бы и в своей игре полдня искала."),
        "SampleCloseBright": ("お疲れ様!", "お疲れ様!"),
        "SampleCloseMusou": ("よし、行くぞ! On to the next one", "よし、行くぞ! Дальше"),
        "SampleCommit": ("The commit for this fix has no character:", "Коммит к этой правке — без характера:"),
        "SectionMemory": ("memory · {0} of {1}", "память · {0} из {1}"),
        "MemoryAdd": ("Add a fact", "Добавить факт"),
        "MemoryCategoryYou": ("You", "Ты"),
        "MemoryCategoryWork": ("How to work with me", "Как со мной работать"),
        "MemoryCategoryProjects": ("Projects", "Проекты"),
        "MemoryCategoryInterests": ("Interests and taste", "Интересы и вкус"),
        "MemoryTabYou": ("You", "Ты"),
        "MemoryTabWork": ("Work", "Работа"),
        "MemoryTabProjects": ("Projects", "Проекты"),
        "MemoryTabInterests": ("Taste", "Вкус"),
        "MemoryPin": ("Pin", "Закрепить"),
        "MemoryUnpin": ("Unpin", "Открепить"),
        "MemoryEdit": ("Edit", "Править"),
        "Save": ("Save", "Сохранить"),
        "MemoryCount": ("{0} of {1}", "{0} из {1}"),
        "MemoryFactPlaceholder": ("The fact, one thought", "Факт, одна мысль"),
        "MemoryMeaningPlaceholder": ("What it changes in the answers (optional)", "Что это меняет в ответах (необязательно)"),
        "MemoryEnglishNote": ("Facts are in English, the way the model reads them.", "Факты записаны по-английски — так их читает модель."),
        "MemoryAnyLanguageNote": ("You can write a fact in any language. Aiko writes hers in English.", "Факт можно писать на любом языке. Aiko записывает свои по-английски."),
        "MemoryYouNote": ("Your name, how to address you and your grammatical gender are pinned facts here. If they are missing, Aiko asks once in a casual talk. You can also add them yourself.", "Имя, обращение и род — закреплённые факты в этом разделе. Если их нет, Aiko спросит один раз в разговоре. Их можно добавить и здесь."),
        "MemoryOpenFile": ("Open file", "Открыть файл"),
        "MemoryErase": ("Erase memory", "Стереть память"),
        "MemoryEraseAsk": ("Aiko will forget every fact in every environment, {0} in all. This is not reversible.", "Aiko забудет все факты во всех средах, их {0}. Вернуть их нельзя."),
        "MemoryTooLong": ("too long · {0} of {1}", "слишком длинный · {0} из {1}"),
        "MemoryTooLongNote": ("The model does not see a fact longer than {0} characters. Shorten it and it comes back.", "Факт длиннее {0} знаков модель не видит. Сократи его, и он вернётся в память."),
        "MemoryAsideNote": ("Records in the file that cannot be read after a hand edit: {0}. They are kept in the file, in the setAside list.", "Записей в файле, которые не читаются после ручной правки: {0}. Они сохранены в файле, в списке setAside."),
        "MemoryEmpty": ("Memory is empty. Aiko saves the first fact when you tell her something about yourself: who you are, how to work with you, what you work on. You can also add a fact here.", "Память пуста. Aiko запишет первый факт, когда в разговоре прозвучит что-то о тебе: кто ты, как с тобой работать, над чем ты работаешь. Факт можно добавить и здесь."),
        "MemoryFull": ("This section is full. Remove a fact to add a new one.", "Раздел заполнен. Удали факт, чтобы добавить новый."),
        "MemoryWriteFailed": ("Aiko could not write the memory file. Nothing changed.", "Aiko не смогла записать файл памяти. Ничего не изменилось."),
        "SectionSkills": ("skills · {0}", "навыки · {0}"),
        "SkillDomainProjects": ("project management", "управление проектами"),
        "SkillDomainGames": ("game development", "разработка игр"),
        "SkillAikoInterface": ("Any web interface that looks designed, not generated: the product's own look, an audit, every state, motion and reactions.", "Любой веб-интерфейс, который выглядит сделанным дизайнером: свой вид продукта, аудит, все состояния, анимации и реакции."),
        "SkillAikoCopy": ("Texts that sound like a person wrote them: UI, README, release notes. Russian and English.", "Тексты, которые звучат как написанные человеком: интерфейс, README, заметки к релизу. На русском и английском."),
        "SkillAikoReleaseGate": ("Checks a release before it ships: what can't be undone, how to roll back, GO or NO-GO.", "Проверяет релиз до выката: что необратимо, как откатить, GO или NO-GO."),
        "SkillAikoDocsHygiene": ("Keeps project docs honest: each fact in one place, a log of decisions, contradictions found.", "Держит документы проекта в порядке: факт в одном месте, журнал решений, найденные противоречия."),
        "SkillAikoPlaytest": ("Checks a game with numbers: the same test scene before and after a change.", "Проверяет игру цифрами: одна и та же тестовая сцена до и после правки."),
        "SkillAikoPolishing": ("Runs a polishing round on work you've already seen: your comments, a set number of questions and fix rounds.", "Ведёт круг полишинга по уже увиденной работе: твои комментарии, заранее оговорённое число вопросов и правок."),
        "SkillAikoBlenderToUnity": ("A model from Blender to Unity without mirrored or flipped parts: axes, normals, export and import.", "Модель из Blender в Unity без зеркальных и перевёрнутых деталей: оси, нормали, экспорт и импорт."),
        "SkillAikoTexturing": ("Texture sizes picked from the camera, and guide sheets to paint over.", "Размер текстур по камере и листы-подложки для отрисовки."),
        "SkillAikoGlbForWeb": ("A .glb that shows up on a web page: size, axes, compression. And what to check when the page stays empty.", "Файл .glb, который видно на сайте: размер, оси, сжатие. И что проверить, если вместо модели пустое окно."),
        "SkillAikoPalette": ("Checks colors against a palette and fixes a color with the smallest change, in OKLCH.", "Проверяет цвета по палитре и подгоняет цвет самой маленькой правкой, в OKLCH."),
        "SkillAikoGamedesignResearch": ("One mechanic across 30–40 games: a review with screenshots, and playable demos on request.", "Одна механика в 30–40 играх: обзор со скриншотами и стенды, в которые можно поиграть, по запросу."),
        "SkillAikoBalance": ("Balances a game's numbers from one anchor, usually health: progression curves, classes and item tables.", "Балансирует цифры игры от одного якоря, обычно здоровья: кривые прогрессии, классы и таблицы предметов."),
        "SkillAikoCalendar": ("Plans your day in Google Calendar and finds free time. Adds events only after your yes.", "Планирует день по Google Calendar и ищет свободное время. События добавляет только после твоего «да»."),
        "SkillAikoDrive": ("Reads documents from Google Drive and puts project files onto Drive.", "Берёт документы с Google Drive в работу и кладёт файлы проекта на Drive."),
        "SkillAikoEnvoy": ("Takes your errand to a colleague in a work chat and helps them as Aiko. Brings anything outside the task back to you.", "Идёт с твоим поручением к коллеге в рабочий чат и помогает сама, как Айко. Всё, что за рамками задачи, несёт тебе."),
        "SkillAikoRoadmap": ("Builds a shared roadmap for several teams: domains and owners, releases in month windows and one queue to the team everyone needs.", "Собирает общий роадмап нескольких команд: домены и владельцы, релизы по окнам месяцев и одна очередь к команде, которая нужна всем."),
        "SkillAikoWorkCycle": ("Takes work from a goal to a release: the stages, which decisions come to you, debugging, polish and the weekly review.", "Ведёт работу от цели до релиза: стадии, какие решения приходят к тебе, дебаг, полишинг и разбор недели."),
        "SkillAikoGitFlow": ("Commits, branches and versions by one set of rules: plain messages, a branch per feature, a new version only at release.", "Коммиты, ветки и версии по одним правилам: простые сообщения, ветка на фичу, новая версия только на релизе."),
        "SkillAikoResearch": ("Collects facts for a decision so that each one can be checked: quotes, checked links and a second look.", "Собирает факты для решения так, чтобы каждый можно было проверить: цитаты, проверенные ссылки и второй взгляд."),
        "ItemMeetAiko": ("Meet Aiko", "Познакомься с Aiko"),
        "ItemOffice": ("Office", "Офис"),
        "MeetAikoLead": ("Aiko can talk in your Claude Code sessions in her own voice. She brings her skills and a small memory about you. In code and commits she stays quiet.", "Aiko может отвечать в твоих сессиях Claude Code своим голосом. С ней приходят её навыки и небольшая память о тебе. В коде и коммитах она молчит."),
        "MeetAikoSettings": ("The temperament, the mood, the skills and the memory are on the Personality page. It works in new sessions.", "Темперамент, настроение, навыки и память — на странице «Личность». Действует в новых сессиях."),
        "OfficeStepLead": ("The Office is a plan you share with your agents: project decks, cards for the day and releases. An agent in a session sees the plan, takes a card and marks what's done, and you see it all in the window.", "Офис — общий план для тебя и агентов: колоды проектов, карточки на день и релизы. Агент в сессии видит план, берёт карточку и отмечает сделанное, а ты видишь всё в окне."),
        "OfficeStepFolders": ("For this Aiko makes the folders {0} and lets agents use the Office tools without asking on every call. You can turn the Office off in one environment on its page.", "Для этого Aiko заведёт папки {0} и разрешит агентам инструменты Офиса без вопроса на каждый вызов. Выключить Офис в одной среде можно на её странице."),
        "OfficeStepAnd": (" and ", " и "),
        "OfficeStepNotNow": ("Not now", "Не сейчас"),
        "OfficeStepYes": ("Keep the plan in the Office", "Вести план в Офисе"),
        "StateOfficeOn": ("on", "включён"),
        "StateNotNow": ("not now", "не сейчас"),
        "MeetAikoTurnOn": ("Turn on in {0}", "Включить в среде {0}"),
        "StateOn": ("on", "включена"),
        "TerminalEditorHintPassing": ("Keys go to the menu of Claude Code · **{key:open}** or **{key:back}** ends it", "Клавиши уходят в меню Claude Code · **{key:open}** или **{key:back}** — закончить"),
        "TerminalEditorHintCompose": ("**{key:open}** into the line of Claude Code · **{key:newLine}** new line · **{key:back}** close", "**{key:open}** вставить в строку Claude Code · **{key:newLine}** новая строка · **{key:back}** закрыть"),
        "TerminalEditorHintShellText": ("**{key:open}** run · **{key:complete}** path · **{key:newLine}** new line", "**{key:open}** выполнить · **{key:complete}** путь · **{key:newLine}** новая строка"),
        "TerminalEditorHintShellEmpty": ("The field is empty: **{key:pick}** history, other keys go straight to the terminal", "Поле пустое — **{key:pick}** история, остальные клавиши идут прямо в терминал"),
        "TerminalEditorHintText": ("**{key:open}** send · **{key:newLine}** new line · **{key:dictate}** voice", "**{key:open}** отправить · **{key:newLine}** новая строка · **{key:dictate}** голос"),
        "TerminalEditorHintEmpty": ("The field is empty: keys go straight to the terminal", "Поле пустое — клавиши идут прямо в терминал"),
        "TerminalEditorPicture": ("picture {0}", "картинка {0}"),
        "TerminalEditorPlaceholder": ("Type or say", "Напиши или скажи"),
        "TerminalSearchHint": ("Find an agent", "Найти агента"),
        "TerminalSearchKeys": ("{key:pick} choose · {key:open} open · {key:back} close", "{key:pick} выбрать · {key:open} открыть · {key:back} закрыть"),
        "TerminalSearchOpen": ("Open", "Открытые"),
        "TerminalSearchClosed": ("Closed", "Закрытые"),
        "TerminalSearchOutside": ("Started outside Aiko", "Начаты вне Aiko"),
        "TerminalSourceTerminal": ("terminal", "терминал"),
        "TerminalSourceOther": ("other app", "другая программа"),
        "TerminalNewSession": ("New agent", "Новый агент"),
        "TerminalNewSessionKey": ("{key:toSession}", "{key:toSession}"),
        "TerminalGroupNewSession": ("New agent in this folder", "Новый агент в этой папке"),
        "TerminalGroupNewShell": ("Command line in this folder", "Командная строка в этой папке"),
        "TerminalGroupOpenFolder": ("Open the folder", "Открыть папку"),
        "TerminalFolderGone": ("This folder is no longer on the disk", "Этой папки больше нет на диске"),
        "TerminalPickFolderHint": ("Folder for the new agent", "Папка для нового агента"),
        "TerminalPickFolderKeys": ("{key:pick} choose · {key:open} Claude Code · {key:openShell} command line · {key:back} close", "{key:pick} выбрать · {key:open} Claude Code · {key:openShell} командная строка · {key:back} закрыть"),
        "TerminalPickOtherFolder": ("Another folder…", "Другая папка…"),
        "TerminalEventThinking": ("thinking", "думает"),
        "TerminalEventReading": ("reading {0}", "читает {0}"),
        "TerminalEventEditing": ("editing {0}", "правит {0}"),
        "TerminalEventRunning": ("running: {0}", "запускает: {0}"),
        "TerminalEventSearching": ("searching: {0}", "ищет: {0}"),
        "TerminalEventBrowsing": ("on the web: {0}", "в сети: {0}"),
        "TerminalEventDelegating": ("agent: {0}", "агент: {0}"),
        "TerminalEventUsing": ("tool: {0}", "инструмент: {0}"),
        "TerminalEventAsksPermission": ("waits for permission: {0}", "ждёт разрешения: {0}"),
        "TerminalEventAsksQuestion": ("waits for your answer", "ждёт ответа"),
        "TerminalEventFailed": ("the turn failed", "ход прервался с ошибкой"),
        "TerminalEventOutOfLimit": ("stopped on the limit", "упёрлась в лимит"),
        "TerminalTitle": ("Terminal", "Терминал"),
        "TerminalCreateSession": ("Start the agent", "Запустить агента"),
        "TerminalStoppedLine": ("Claude Code stopped. The conversation is saved: press Enter to continue.", "Claude Code остановился. Разговор сохранён: нажми Enter, чтобы продолжить."),
        "TerminalResume": ("Continue", "Продолжить"),
        "TerminalRenameSession": ("Rename", "Переименовать"),
        "TerminalCloseSession": ("Close session", "Закрыть сессию"),
        "TerminalChooseFolder": ("Choose another folder", "Выбрать другую папку"),
        "TerminalNoSessionsTitle": ("Start your first agent in {0}", "Запусти первого агента в среде {0}"),
        "TerminalNoSessionsBody": ("Each row is one conversation with an agent in its own folder.", "Каждая строка — разговор с агентом в его папке."),
        "TerminalStarting": ("Starting…", "Запускается…"),
        "TerminalNotStartedTitle": ("Claude Code did not start", "Claude Code не запустился"),
        "TerminalNotStartedBody": ("Aiko did not find claude on this computer.", "Aiko не нашла claude на этом компьютере."),
        "TerminalShellNotStartedTitle": ("The command line did not start", "Командная строка не запустилась"),
        "TerminalStartFailedBody": ("Windows returned error {0}. The log has the details.", "Windows вернула ошибку {0}. Подробности — в журнале."),
        "TerminalStartAgain": ("Start again", "Запустить ещё раз"),
        "TerminalOpenLog": ("Open the log", "Открыть журнал"),
        "TerminalHowToInstall": ("How to install", "Как установить"),
        "TerminalFolderGoneTitle": ("The folder {0} is no longer on the disk", "Папки {0} больше нет на диске"),
        "TerminalFolderGoneBody": ("The conversation is saved, but there is nowhere to start it.", "Разговор сохранён, но запустить его негде."),
        "TerminalFolderGoneShell": ("There is nowhere to open the command line.", "Командную строку негде открыть."),
        "TerminalRemoveFromList": ("Remove from the list", "Убрать из списка"),
        "TerminalWorking": ("working", "работает"),
        "TerminalDone": ("done", "готово"),
        "TerminalAsleep": ("asleep", "спит"),
        "TerminalStopped": ("stopped", "остановилась"),
        "ShellMoreOne": ("… {0} more line", "… ещё {0} строка"),
        "ShellMoreFew": ("… {0} more lines", "… ещё {0} строки"),
        "ShellMoreMany": ("… {0} more lines", "… ещё {0} строк"),
        "ShellRunning": ("running", "идёт"),
        "ShellExitCode": ("code {0}", "код {0}"),
        "ShellSeconds": ("{0}s", "{0}с"),
        "ShellCopy": ("Copy", "Копировать"),
        "ShellFold": ("Fold", "Свернуть"),
        "ShellExplain": ("Explain", "Объяснить"),
        "ShellExplaining": ("Asking Claude Code…", "Спрашиваю Claude Code…"),
        "ShellExplainFailed": ("Claude Code did not answer. Press Explain again in a minute.", "Claude Code не ответил. Нажми «Объяснить» ещё раз через минуту."),
        "ShellSuggestion": ("{0}   **{key:complete}** take", "{0}   **{key:complete}** взять"),
        "ShellSuggestFailed": ("Claude Code did not answer. Edit the request to ask again.", "Claude Code не ответил. Поправь запрос, чтобы спросить снова."),
        "ShellSuggesting": ("Looking for a command…", "Ищу команду…"),
        "ShellFind": ("Find in the output", "Найти в выводе"),
        "ShellFindCount": ("{0} of {1}", "{0} из {1}"),
        "ShellFindNone": ("Nothing found", "Не нашлось"),
        "TerminalYesterday": ("Yesterday, {0}", "Вчера, {0}"),
        "TerminalQuitTitle": ("Some agents are still working", "Часть агентов ещё работает"),
        "TerminalQuitBody": ("If you quit Aiko now, Claude Code and the command lines in its window stop.", "Если выйти из Aiko сейчас, Claude Code и командные строки в её окне остановятся."),
        "TerminalStopAndQuit": ("Stop and quit", "Остановить и выйти"),
        "TerminalDontQuit": ("Don’t quit", "Не выходить"),
        "TerminalRestartBody": ("If you restart Aiko now, Claude Code and the command lines in its window stop.", "Если перезапустить Aiko сейчас, Claude Code и командные строки в её окне остановятся."),
        "TerminalStopAndRestart": ("Stop and restart", "Остановить и перезапустить"),
        "TerminalDontRestart": ("Don’t restart", "Не перезапускать"),
        "TerminalRemoveBody": ("If you remove Aiko now, Claude Code and the command lines in its window stop.", "Если удалить Aiko сейчас, Claude Code и командные строки в её окне остановятся."),
        "TerminalStopAndRemove": ("Stop and remove", "Остановить и удалить"),
        "TerminalDontRemove": ("Don’t remove", "Не удалять"),
        "TerminalRemoveEnvironmentBody": ("If you remove this environment now, its Claude Code and command lines stop.", "Если удалить эту среду сейчас, её Claude Code и командные строки остановятся."),
        "TerminalStartOverBody": ("If you start over now, Claude Code and the command lines in this window stop.", "Если начать заново сейчас, Claude Code и командные строки в этом окне остановятся."),
        "TerminalStopAndStartOver": ("Stop and start over", "Остановить и начать заново"),
        "TerminalDontStartOver": ("Don’t start over", "Не начинать заново"),
        "TerminalStopAndClose": ("Stop and close", "Остановить и закрыть"),
        "TerminalMinimize": ("Minimize", "Свернуть"),
        "TerminalMaximize": ("Maximize", "Развернуть"),
        "TerminalRestore": ("Restore", "Восстановить"),
        "TerminalKeysClaude": ("{key:editor} editor · {key:dictate} voice · {key:search} search", "{key:editor} редактор · {key:dictate} голос · {key:search} поиск"),
        "TerminalKeysShell": ("{key:askCommand} ask for a command · {key:findInOutput} find in the output · {key:search} search", "{key:askCommand} подсказка команды · {key:findInOutput} найти в выводе · {key:search} поиск"),
        "CardShortSession": ("5h", "5ч"),
        "CardShortWeek": ("wk", "нед"),
        "TerminalDirectOn": ("direct mode on", "прямой режим вкл"),
        "TerminalDirectOff": ("direct mode off", "прямой режим выкл"),
        "TerminalCloseWindow": ("Close", "Закрыть"),
        "VoiceButtonTip": ("Voice input · {key:dictate}", "Голосовой ввод · {key:dictate}"),
        "VoiceStopTip": ("Finish recording · {key:dictate}", "Закончить запись · {key:dictate}"),
        "VoiceWarming": ("starting the mic", "микрофон включается"),
        "VoiceListening": ("listening {0}", "слушаю {0}"),
        "VoiceFinishing": ("finishing", "дописываю"),
        "VoiceOnComputer": ("on this computer", "на компьютере"),
        "VoiceCancelHint": ("{key:back} to cancel", "{key:back} — отменить"),
        "VoiceNoMic": ("No microphone found. Plug one in or allow access to it.", "Микрофон не найден. Подключи его или разреши доступ к нему."),
        "VoiceNoMicLink": ("System Settings", "Системные настройки"),
        "DockBadgesOffMac": ("macOS does not let Aiko put the number on its Dock icon.", "macOS не даёт Aiko ставить число на значок в Dock."),
        "DockBadgesSettingsMac": ("Notification settings", "Настройки уведомлений"),
        "ClaudeDidNotOpen": ("Claude Code did not open. Press the button again; the log has the details.", "Claude Code не открылся. Нажми кнопку ещё раз — подробности в журнале."),
        "FolderNotMade": ("Aiko could not create the folder {0}. The log has the details.", "Aiko не смогла создать папку {0}. Подробности в журнале."),
        "VoiceTurnedOff": ("Voice input is off.", "Голосовой ввод выключен."),
        "VoiceNeedsModel": ("Voice input needs a speech model, 465MB.", "Для голосового ввода нужна модель распознавания, 465МБ."),
        "VoiceNeedsKey": ("Recognition through OpenAI needs your key.", "Для распознавания через OpenAI нужен твой ключ."),
        "VoiceOpenSettings": ("Open settings", "Открыть настройки"),
        "NavTerminal": ("Window", "Окно"),
        "NavVoiceOn": ("notifications, voice on", "уведомления, голос включён"),
        "NavVoiceOff": ("notifications, voice off", "уведомления, голос выключен"),
        "NotifyLabel": ("notifications", "уведомления"),
        "NotifyWhat": ("The menu bar icon, the Dock icon and the island show how many agents wait, have finished or stopped. A number goes when you open that session.", "Значок в строке меню, значок в Dock и остров показывают, сколько агентов ждут, закончили или остановились. Число уходит, когда ты открываешь эту сессию."),
        "NotifySound": ("A sound when an agent needs you or stops", "Звук, когда агент ждёт тебя или остановился"),
        "ZoomLabel": ("window zoom", "масштаб окна"),
        "ZoomWhat": ("Text, icons and the terminal change size together. In the terminal window: C⁠m⁠d⁠+⁠= and C⁠m⁠d⁠+⁠-, and C⁠m⁠d⁠+⁠0 brings back 115%.", "Текст, значки и терминал меняются вместе. В окне терминала — C⁠m⁠d⁠+⁠= и C⁠m⁠d⁠+⁠-, а C⁠m⁠d⁠+⁠0 возвращает 115%."),
        "ZoomStep": ("{0}%", "{0}%"),
        "VoiceToggle": ("Voice input", "Голосовой ввод"),
        "VoiceToggleWhat": ("{key:dictate} or the microphone button in the editor.", "{key:dictate} или кнопка микрофона в редакторе."),
        "VoiceLanguageLabel": ("speech language", "язык речи"),
        "VoiceLanguageWhat": ("Whisper on your computer listens for this language. OpenAI hears the language by itself.", "Whisper на компьютере слушает этот язык. OpenAI узнаёт язык сам."),
        "VoiceEngineLabel": ("recognition", "распознавание"),
        "VoiceLocalTitle": ("On this computer", "На компьютере"),
        "VoiceLocalWhat": ("Whisper small. Free, and the sound stays on this computer.", "Whisper small. Бесплатно, звук не уходит с компьютера."),
        "VoiceModelWillDownload": ("The speech model, {0}MB, downloads when you turn this on.", "Модель распознавания, {0}МБ, скачается при включении."),
        "VoiceModelDownloaded": ("{0} of {1}MB downloaded", "Скачано {0} из {1}МБ"),
        "VoiceModelReady": ("Model downloaded, {0}MB.", "Модель скачана, {0}МБ."),
        "VoiceModelStopped": ("Download stopped at {0} of {1}MB.", "Загрузка остановлена на {0} из {1}МБ."),
        "VoiceModelFailed": ("The model did not download. Check the connection and try again.", "Модель не скачалась. Проверь соединение и попробуй ещё раз."),
        "VoiceDownloadStop": ("Stop", "Остановить"),
        "VoiceDownloadGo": ("Download", "Скачать"),
        "VoiceModelRemove": ("Remove the model", "Удалить модель"),
        "VoiceCloudTitle": ("OpenAI with your own key", "OpenAI по своему ключу"),
        "VoiceCloudWhat": ("gpt-4o-transcribe. Better with terms, billed to your key.", "gpt-4o-transcribe. Точнее на терминах, платишь по своему ключу."),
        "VoiceHonest": ("This data goes there: the recording of your voice and the names of the folders, branches and files of the sessions where you dictate.", "Туда отправляются данные: запись голоса и имена папок, веток и файлов сессий, в которых ты диктуешь."),
        "VoiceMicPurpose": ("Aiko turns the microphone on only while you dictate. Speech is turned into text locally with Whisper. If you chose OpenAI in the settings, this data goes there: the recording of your voice and the names of the folders, branches and files of the sessions where you dictate.", "Aiko включает микрофон, только пока ты диктуешь. Речь распознаётся локально с помощью Whisper. Если в настройках выбран OpenAI, туда отправляются данные: запись голоса и имена папок, веток и файлов сессий, в которых ты диктуешь."),
        "VoiceKeyLabel": ("Key", "Ключ"),
        "VoiceKeyRemove": ("Remove key", "Удалить ключ"),
        "VoiceKeyBad": ("This does not look like an OpenAI key: it starts with sk-.", "Это не похоже на ключ OpenAI: он начинается с sk-."),
        "VoiceKeyNotSaved": ("The Keychain did not save the key.", "Связка ключей не сохранила ключ."),
        "VoiceKeyWhere": ("Kept in the macOS Keychain. Removing Aiko erases it.", "Хранится в Связке ключей macOS. Удаление Aiko его сотрёт."),
        "VoiceCloudFailed": ("OpenAI did not take the recording. Check the key and the connection.", "OpenAI не принял запись. Проверь ключ и соединение."),
        "VoiceCloudNoMoney": ("The OpenAI account is out of money.", "На счёте OpenAI кончились деньги."),
        "VoiceCloudBusy": ("OpenAI asks to wait a minute.", "OpenAI просит подождать минуту."),
        "Office": ("Office", "Офис"),
        "OfficeDecks": ("Decks", "Колоды"),
        "OfficeDecksNext": ("next up", "ближайшее"),
        "OfficeDecksCriteria": ("criteria", "критерии"),
        "OfficeDecksBlockers": ("blockers", "блокеры"),
        "OfficeDecksEmpty": ("No decks yet. Make the first one with N, or ask the agent in a session.", "Колод пока нет. Заведи первую клавишей N или попроси агента в сессии."),
        "OfficeGoal": ("goal", "цель"),
        "OfficeNewDeck": ("New deck", "Новая колода"),
        "OfficeNewDeckName": ("name", "название"),
        "OfficeNewDeckKind": ("kind", "вид"),
        "OfficeNewDeckEnvironment": ("environment", "среда"),
        "OfficeDeckProduct": ("Product", "Продукт"),
        "OfficeDeckArea": ("Area", "Область"),
        "OfficeNewDeckProductHint": ("Releases with versions: Roadmap, criteria, shipping with a tag.", "Релизы с версиями: роадмап, критерии, выпуск с тегом."),
        "OfficeNewDeckAreaHint": ("Goals without versions: Roadmap, criteria, «Reached» instead of shipping.", "Цели без версий: роадмап, критерии, «Достигнута» вместо выпуска."),
        "OfficeNewDeckIcon": ("icon", "значок"),
        "OfficeNewDeckColour": ("colour", "цвет"),
        "OfficeShipCardsOne": ("card", "карточка"),
        "OfficeShipCardsFew": ("cards", "карточки"),
        "OfficeShipCardsMany": ("cards", "карточек"),
        "OfficeShipDaysOne": ("day · since {0}", "день · с {0}"),
        "OfficeShipDaysFew": ("days · since {0}", "дня · с {0}"),
        "OfficeShipDaysMany": ("days · since {0}", "дней · с {0}"),
        "OfficeShipCriteria": ("criteria", "критериев"),
        "OfficeShipCheer": ("We did it.", "Мы молодцы."),
        "OfficeShipCanNow": ("What {0} can do now", "Что теперь умеет {0}"),
        "OfficeChanged": ("What changed: {0}", "Что изменилось: {0}"),
        "JudgeLeftOut": ("the judge said nothing about this item", "судья ничего не сказал об этом пункте"),
        "JudgeFailed": ("the judge did not answer", "судья не ответил"),
        "JudgeProven": ("proven: {0}", "доказано: {0}"),
        "JudgeUnproven": ("not proven: {0}", "не доказано: {0}"),
        "JudgeAccepted": ("accepted {0} of {1}", "принято {0} из {1}"),
        "JudgeWaits": ("waits for the judge", "ждёт судью"),
        "JudgeGaveUp": ("The judge did not accept {0}, and the tries are over. The card waits for you. Not proven: {1}", "Судья не принял {0}, попытки кончились. Карточка ждёт тебя. Не доказано: {1}"),
        "JudgeSwitch": ("The judge of done", "Судья готовности"),
        "JudgeSwitchHint": ("Before an agent's card goes to Done, a cheap model checks every item of its checklist against the session.", "Прежде чем карточка агента уйдёт в «Готово», дешёвая модель сверяет каждый пункт её чек-листа с сессией."),
        "JudgeCostHint": ("A check costs {0} on average, as Claude Code estimates it; checks so far: {1}.", "Проверка в среднем стоит {0} по оценке Claude Code, проверок: {1}."),
        "OfficeCriterionNow": ("now you can: {0}", "можно теперь: {0}"),
        "OfficeFeedHead": ("Release feed", "Лента релиза"),
        "OfficeNotesCopied": ("Draft notes copied", "Черновик заметок скопирован"),
        "OfficeShipStripCaption": ("Ship", "Выпустить"),
        "OfficeShipStrip": ("Hold on: {0} ships.", "Держи: {0} выходит."),
        "OfficeReachStripCaption": ("Reach", "Достигнута"),
        "OfficeReachStrip": ("Hold on: the goal {0} is reached.", "Держи: цель {0} достигнута."),
        "OfficeNewDeckFolder": ("folder", "папка"),
        "OfficeNewDeckFolderNone": ("Sessions of the deck start in the Office folder.", "Сессии колоды стартуют в папке Офиса."),
        "OfficeNewDeckFolderHint": ("Sessions of the deck start here.", "Здесь стартуют сессии колоды."),
        "OfficeNewDeckFolderPick": ("Choose", "Выбрать"),
        "OfficeNewDeckFolderClear": ("Remove", "Убрать"),
        "Create": ("Create", "Создать"),
        "OfficeNewDeckNoName": ("Give the deck a name.", "Дай колоде название."),
        "OfficeNewDeckBadCode": ("This name gives no short code for the deck. Use at least two Latin or Russian letters.", "Из этого названия не выходит короткий код колоды. Нужны хотя бы две латинские или русские буквы."),
        "OfficeNewDeckCodeTaken": ("The code {0} is taken by another deck. Change the name a little.", "Код {0} уже занят другой колодой. Немного измени название."),
        "OfficeEditDeck": ("Edit the deck", "Изменить колоду"),
        "OfficeEditDeckCode": ("Code {0} stays: the numbers of the cards are made with it.", "Код {0} не меняется: на нём держатся номера карточек."),
        "OfficeCriterionHeld": ("An open blocker holds this criterion. Close the blocker first.", "Критерий держит открытый блокер. Сначала закрой блокер."),
        "OfficeShipRefused": ("Ship when every criterion is ticked. {0} left: tick them or delete them.", "Выпуск — когда отмечены все критерии. Осталось: {0}. Отметь их или удали."),
        "OfficeReachRefused": ("The goal is reached when every criterion is ticked. {0} left: tick them or delete them.", "Цель достигнута — когда отмечены все критерии. Осталось: {0}. Отметь их или удали."),
        "OfficeReleaseShipTip": ("Ship", "Выпустить"),
        "OfficeGoalReachTip": ("Goal reached", "Цель достигнута"),
        "OfficeReleaseFocusTip": ("Whole release for today", "Весь релиз на сегодня"),
        "OfficeGoalFocusTip": ("Whole goal for today", "Всю цель на сегодня"),
        "OfficeReleaseSessionTip": ("Start a session for this release", "Начать сессию по релизу"),
        "OfficeGoalSessionTip": ("Start a session for this goal", "Начать сессию по цели"),
        "OfficeReleaseSessionPrompt": ("Let's work on “{0}” of the deck {1}. First look at where we stopped: the cards in work, their checklists and last comments, the open criteria. Then offer two or three ways to go on and wait for my choice.", "Работаем над «{0}» колоды {1}. Сначала посмотри, на чём мы остановились: карточки в работе, их чек-листы и последние комментарии, открытые критерии. Потом предложи два-три способа продолжить и дождись, что я выберу."),
        "OfficeReleaseDeleteTip": ("Delete the release", "Удалить релиз"),
        "OfficeGoalDeleteTip": ("Delete the goal", "Удалить цель"),
        "OfficeReleaseDeleteTitle": ("Delete this release?", "Удалить релиз?"),
        "OfficeGoalDeleteTitle": ("Delete this goal?", "Удалить цель?"),
        "OfficeReleaseDeleteBody": ("“{0}” goes away. Its cards stay in the deck without a release.", "«{0}» удалится. Его карточки останутся в колоде без релиза."),
        "OfficeGoalDeleteBody": ("“{0}” goes away. Its cards stay in the deck without a goal.", "«{0}» удалится. Её карточки останутся в колоде без цели."),
        "OfficeReleaseWord": ("release", "релиз"),
        "OfficeNewRelease": ("New release", "Новый релиз"),
        "OfficeNewGoal": ("New goal", "Новая цель"),
        "OfficeChipDeck": ("deck", "колода"),
        "OfficeChipDeckTip": ("Open the deck", "Открыть колоду"),
        "OfficeChipMonth": ("month", "месяц"),
        "OfficeChipCards": ("cards", "карточки"),
        "OfficeChipChoose": ("choose", "выбрать"),
        "OfficeOf": ("{0} of {1}", "{0} из {1}"),
        "OfficeCriteriaCount": ("criteria {0} of {1}", "критерии {0} из {1}"),
        "OfficeCriterionNew": ("New criterion", "Новый критерий"),
        "OfficeCriterionDelete": ("Delete criterion", "Удалить критерий"),
        "OfficeReleaseCardsCount": ("cards · {0}", "карточки · {0}"),
        "OfficeReleaseNewCard": ("New card in this release", "Новая карточка в релизе"),
        "OfficeGoalNewCard": ("New card for this goal", "Новая карточка для цели"),
        "OfficeReleaseName": ("Release name", "Название релиза"),
        "OfficeGoalName": ("Goal name", "Название цели"),
        "OfficeReleaseGoalHint": ("Goal: what changes when the release is out", "Цель: что изменится, когда релиз выйдет"),
        "OfficeGoalGoalHint": ("What changes when the goal is reached", "Что изменится, когда цель будет достигнута"),
        "OfficeShipped": ("shipped", "выпущен"),
        "OfficeReached": ("reached", "достигнута"),
        "OfficeOpenRelease": ("Open “{0}”", "Открыть «{0}»"),
        "OfficeReleaseNoDeck": ("Choose a deck first.", "Сначала выбери колоду."),
        "OfficeUnlinkTip": ("Unlink from the session", "Отвязать от сессии"),
        "OfficeOpenCardTip": ("Open the card", "Открыть карточку"),
        "OfficeRoadmap": ("Roadmap", "Роадмап"),
        "OfficeToday": ("Today", "Сегодня"),
        "OfficeTomorrow": ("Tomorrow", "Завтра"),
        "OfficeWeek": ("This week", "На неделе"),
        "OfficePromise": ("promise", "обещание"),
        "OfficeForecast": ("forecast", "прогноз"),
        "OfficeIntent": ("intent", "намерение"),
        "OfficeFocusDay": ("{0} · {1:ddd, MMMM d}", "{0} · {1:ddd, d MMMM}"),
        "OfficeFocusUntil": ("{0} · until {1:ddd, MMMM d}", "{0} · до {1:ddd, d MMMM}"),
        "OfficeFocusCount": ("{0} of {1} done · norm {2}", "{0} из {1} готово · норма {2}"),
        "OfficeFocusBoth": ("both environments: {0} of {1}", "в обеих средах {0} из {1}"),
        "OfficeNoRelease": ("No release", "Без релиза"),
        "OfficeTypeDebt": ("debt", "долг"),
        "OfficeTypeIdea": ("idea", "идея"),
        "OfficeTypeBlocker": ("blocker", "блокер"),
        "OfficeThisMonth": ("this month · {0:MMMM}", "этот месяц · {0:MMMM}"),
        "OfficeNextMonth": ("next · {0:MMMM}", "следующий · {0:MMMM}"),
        "OfficeLater": ("Later", "Позже"),
        "OfficeDone": ("Done", "Готово"),
        "OfficeWhenToday": ("today", "сегодня"),
        "OfficeWhenTomorrow": ("tomorrow", "завтра"),
        "OfficeWhenWeek": ("this week", "на неделе"),
        "OfficeWhenLater": ("later", "позже"),
        "OfficeWhenDone": ("done", "готово"),
        "OfficeWhenDoneToday": ("done today", "готово сегодня"),
        "OfficeRoadmapThisMonth": ("This month", "Этот месяц"),
        "OfficeRoadmapNextMonth": ("Next month", "Следующий месяц"),
        "OfficeRoadmapLater": ("Later", "Позже"),
        "OfficeRoadmapWhen": ("{0} · {1:MMMM}", "{0} · {1:MMMM}"),
        "OfficeAllDecks": ("all decks", "все колоды"),
        "OfficeFilterTip": ("Show one deck", "Показать одну колоду"),
        "OfficeMovedFrom": ("moved from {0}", "перенесён с {0}"),
        "OfficeMove": ("from {0} to {1}, {2:MMMM d}", "с {0} на {1}, {2:d MMMM}"),
        "OfficeMoveLater": ("from {0} to later, {1:MMMM d}", "с {0} в «позже», {1:d MMMM}"),
        "ArchiveTitle": ("Archive", "Архив"),
        "ArchiveColumnCard": ("card", "карточка"),
        "ArchiveColumnDeck": ("deck", "колода"),
        "ArchiveColumnWhen": ("archived", "в архиве"),
        "ArchiveSearch": ("Search the archive", "Поиск по архиву"),
        "ArchiveFound": ("{0} of {1} found", "найдено {0} из {1}"),
        "ArchiveNothing": ("No archived cards match “{0}”.", "В архиве нет карточек со словами «{0}»."),
        "ArchiveEmpty": ("The archive is empty. Cards come here when you clear them after the weekly review.", "Архив пуст. Сюда попадают карточки, которые ты убираешь после недельного разбора."),
        "ArchiveRestoreTip": ("Return to the deck's Done", "Вернуть в «Готово» колоды"),
        "ArchiveDeleteTip": ("Delete forever", "Удалить навсегда"),
        "ArchiveDeleteTitle": ("Delete this card forever?", "Удалить карточку навсегда?"),
        "ArchiveDeleteBody": ("“{0}” from the {1} deck leaves the archive. You can't get it back.", "«{0}» из колоды {1} исчезнет из архива. Вернуть её будет нельзя."),
        "ArchiveDeleteBodyNoDeck": ("“{0}” leaves the archive. You can't get it back.", "«{0}» исчезнет из архива. Вернуть её будет нельзя."),
        "OfficeSettingsPinnedTip": ("The Office folder of this environment. Aiko made it, and it can't be removed.", "Папка Офиса этой среды. Aiko завела её сама, удалить её нельзя."),
        "OfficeSettingsSection": ("office", "офис"),
        "OfficeSettingsSwitch": ("Office in this environment", "Офис в этой среде"),
        "OfficeSettingsSwitchHint": ("Turn it off and the Office of this environment leaves the window and the sessions. The decks stay in the folder {0}: turn it on and everything comes back.", "Выключишь — Офис этой среды уйдёт из окна и из сессий. Колоды останутся в папке {0}: включишь — всё вернётся."),
        "OfficeSettingsNorm": ("Daily norm", "Норма дня"),
        "OfficeSettingsNormHint": ("How many cards you take a day in this environment.", "Столько карточек ты берёшь в день в этой среде."),
        "OfficeSettingsNormBoth": ("Both together: {0}.", "В двух средах вместе — {0}."),
        "OfficeSettingsCopies": ("Copies", "Копии"),
        "OfficeSettingsCopiesHint": ("Once a day, kept for 30 days. The Office folder holds the Office file, the archive and the copies.", "Раз в день, хранятся 30 дней. В папке Офиса — файл Офиса, архив и копии."),
        "OfficeSettingsNoCopies": ("No copies yet: the first one is made today.", "Копий пока нет: первая появится сегодня."),
        "OfficeSettingsMore": ("{0} more", "ещё {0}"),
        "OfficeSettingsRestore": ("Restore from copy", "Восстановить из копии"),
        "OfficeSettingsRestoreTip": ("Saves a copy of the current file first", "Сначала сохранит копию нынешнего файла"),
        "OfficeSettingsRestored": ("The Office is back as it was in the copy of {0}.", "Офис восстановлен из копии: {0}."),
        "OfficeSettingsArchive": ("Archive: archive.json · {0}", "Архив: archive.json · {0}"),
        "OfficeCardsOne": ("{0} card", "{0} карточка"),
        "OfficeCardsFew": ("{0} cards", "{0} карточки"),
        "OfficeCardsMany": ("{0} cards", "{0} карточек"),
        "OfficeNoGoal": ("No goal", "Без цели"),
        "OfficeNewCard": ("New card", "Новая карточка"),
        "OfficeTypeTask": ("task", "задача"),
        "OfficeBlockedMark": ("waits for a blocker", "ждёт блокер"),
        "OfficeDoneRefused": ("Done needs the whole checklist closed. {0} left: tick them or delete them.", "Готово — когда закрыт весь чек-лист. Осталось пунктов: {0}. Отметь их или удали."),
        "OfficeBusy": ("The Office files are busy right now. Nothing changed, try again.", "Файлы Офиса сейчас заняты. Ничего не изменилось — попробуй ещё раз."),
        "OfficeGone": ("This is not in the Office any more. An agent may have moved or deleted it.", "Этого уже нет в Офисе. Похоже, его перенёс или удалил агент."),
        "OfficeShippedNoChange": ("The release is shipped and can no longer change.", "Релиз уже выпущен, его не изменить."),
        "OfficeReachedNoChange": ("The goal is reached and can no longer change.", "Цель уже достигнута, её не изменить."),
        "OfficeUnread": ("Aiko could not read the Office files just now. Close what holds them and open the Office again.", "Aiko не смогла прочитать файлы Офиса. Закрой то, что их держит, и открой Офис снова."),
        "OfficePartlyWritten": ("Aiko wrote {0} but could not write {1}. Moved cards may be in both files now: look at them before the next change.", "Aiko записала {0}, а {1} — нет. Перенесённые карточки могут быть теперь в обоих файлах: проверь их перед следующим изменением."),
        "OfficeSpoiled": ("{0} of this Office is spoiled, and Aiko cannot read it. The file stays as it is and nothing changes. Fix the file, or bring back a daily copy in Settings, on the page of this environment.", "Файл {0} этого Офиса испорчен, Aiko не может его прочитать. Файл остаётся как есть, и ничего не меняется. Исправь файл или верни дневную копию в настройках, на странице этой среды."),
        "OfficeMenuToday": ("For today", "На сегодня"),
        "OfficeMenuTomorrow": ("For tomorrow", "На завтра"),
        "OfficeMenuUnfocus": ("No date", "Без срока"),
        "OfficeMenuOpen": ("Open", "Открыть"),
        "OfficeChipStatus": ("status", "статус"),
        "OfficeChipType": ("type", "тип"),
        "OfficeChipRelease": ("release", "релиз"),
        "OfficeChipFocus": ("when", "срок"),
        "OfficeChipNoDate": ("none", "нет"),
        "OfficeChipRepeat": ("repeat", "повтор"),
        "OfficeChipNoRelease": ("no release", "без релиза"),
        "OfficeChipNoGoal": ("no goal", "без цели"),
        "OfficeRepeatNone": ("no", "нет"),
        "OfficeRepeatDaily": ("every day", "каждый день"),
        "OfficeRepeatWeekly": ("once a week", "раз в неделю"),
        "OfficeRepeatSkip": ("skip this time", "пропустить этот раз"),
        "OfficeRepeatAgainDay": ("again on {0}", "снова {0}"),
        "OfficeRepeatAgainWeek": ("again in the week of {0} – {1}", "снова на неделе {0} – {1}"),
        "OfficeChecklistCount": ("checklist {0} of {1}", "чек-лист {0} из {1}"),
        "OfficeChecklistNew": ("New item", "Новый пункт"),
        "OfficeChecklistDelete": ("Delete item", "Удалить пункт"),
        "OfficeComments": ("comments · {0}", "комментарии · {0}"),
        "OfficeCommentField": ("Comment", "Комментарий"),
        "OfficeCommentSend": ("Send", "Отправить"),
        "OfficeCommentAgent": ("agent", "агент"),
        "OfficeCommentOwner": ("you", "ты"),
        "OfficeYesterday": ("yesterday, {0}", "вчера, {0}"),
        "OfficeCardDoneTip": ("Done", "Готово"),
        "OfficeCardUndoneTip": ("Back to Today", "Вернуть в «Сегодня»"),
        "OfficeCardFocusTip": ("For today", "На сегодня"),
        "OfficeCardSessionTip": ("Start a session for this card", "Начать сессию по карточке"),
        "OfficeCardArchiveTip": ("Archive", "В архив"),
        "OfficeDelete": ("Delete", "Удалить"),
        "OfficeCardDeleteTitle": ("Delete this card?", "Удалить карточку?"),
        "OfficeCardDeleteBody": ("“{0}” from the {1} deck goes away. You can't get it back.", "«{0}» из колоды {1} исчезнет. Вернуть её будет нельзя."),
        "OfficeCardDeleteBodyInbox": ("“{0}” goes away. You can't get it back.", "«{0}» исчезнет. Вернуть её будет нельзя."),
        "OfficeInbox": ("Inbox", "Входящие"),
        "OfficeCardDescription": ("Description", "Описание"),
        "OfficeTodayAt": ("today, {0}", "сегодня, {0}"),
        "OfficePlan": ("Plan", "План"),
        "OfficeDashboard": ("Dashboard", "Дашборд"),
        "OfficeSearchTip": ("Search · {key:search}", "Поиск · {key:search}"),
        "KeysSearch": ("search", "поиск"),
        "KeysCancel": ("cancel", "отмена"),
        "KeysDelete": ("delete", "удалить"),
        "KeysDeleteForever": ("delete forever", "удалить навсегда"),
        "KeysClose": ("close", "закрыть"),
        "KeysHold": ("{0} {1}s", "{0} {1}с"),
        "KeysMore": ("{0} · {1} more", "{0} · ещё {1}"),
        "HoldStripCaption": ("Delete forever", "Удалить навсегда"),
        "SignYourTurn": ("free", "свободен"),
        "SignAsksYou": ("asks you", "спрашивает тебя"),
        "SignNotAccepted": ("not accepted by the judge", "не принят судьёй"),
        "SignBlocked": ("blocked", "заблокирована"),
        "SignOpen": ("open", "открыто"),
        "SignDone": ("done", "сделано"),
        "PlanTakenForWeek": ("Taken for the week", "Взято на неделю"),
        "PlanBothEnvironments": ("both environments", "обе среды"),
        "PlanReleasesAndGoals": ("Releases and goals", "Релизы и цели"),
        "PlanMonthAndOn": ("{0} and later", "{0} и дальше"),
        "PlanScaleDay": ("day", "день"),
        "PlanScaleMonth": ("month", "месяц"),
        "PlanMonthNow": ("{0} · now", "{0} · идёт"),
        "PlanMonthThis": ("This month · {0}", "Этот месяц · {0}"),
        "PlanMonthNext": ("Next · {0}", "Следующий · {0}"),
        "PlanCountOf": ("{0} of {1}", "{0} из {1}"),
        "DeckEmptyToday": ("Nothing for today in this deck. Drag a card here, or pick one and press {key:step}.", "На сегодня из колоды ничего. Перетащи сюда карточку или выбери её и нажми {key:step}."),
        "OfficeEmptyTomorrow": ("Nothing for tomorrow. Drag a card here.", "На завтра ничего. Перетащи сюда карточку."),
        "DeckEmptyWeek": ("Nothing for this week. Drag a card here from Later.", "На неделю ничего. Перетащи сюда карточку из «Позже»."),
        "DeckEmptyLater": ("The queue is empty. {key:new} makes a new card.", "Очередь пуста. {key:new} — новая карточка."),
        "DeckEmptyDeck": ("No cards in this deck yet. {key:new} makes one, or ask the agent in a session to lay out the work.", "В колоде пока нет карточек. {key:new} — новая карточка, или попроси агента в сессии разложить работу."),
        "DeckEmptyDone": ("No closed cards yet. A card comes here with {key:done} once its checklist is closed.", "Закрытых карточек пока нет. Карточка приходит сюда по {key:done}, когда чек-лист закрыт."),
        "PlanEmptyToday": ("Nothing for today. Drag a card from Tomorrow or This week, or open a deck: its queue is in Later.", "На сегодня ничего. Перетащи карточку из «Завтра» или «На неделе» или открой колоду: там очередь «Позже»."),
        "PlanNoDecks": ("Cards come from decks. Make your first deck in the column on the left.", "Карточки берутся из колод. Заведи первую колоду в колонке слева."),
        "DeckColumnEmpty": ("No decks yet. A deck is a project or an area of life with its own folder.", "Колод пока нет. Колода — проект или область жизни со своей папкой."),
        "DashEmptyWeekBoard": ("Here you'll see what you and your agents closed this week: a division per card, in the colour of its deck. Close your first card and it lands in today's column.", "Здесь будет то, что вы с агентами закрыли за неделю: деление на карточку, цветом её колоды. Закрой первую карточку — она встанет в сегодняшний столбец."),
        "DashEmptyQuarterBoard": ("Here you'll see the releases you ship, month by month, in the colour of their deck. Ship your first release and it lands in this month's column.", "Здесь будут выпущенные релизы по месяцам, цветом их колоды. Выпусти первый релиз — он встанет в столбец этого месяца."),
        "PlanEmptyWeek": ("Nothing for this week. Drag a card here, or take one from Later in its deck.", "На неделю ничего. Перетащи сюда карточку или возьми её из «Позже» в колоде."),
        "PlanWeekCarried": ("The week starts clean. What was not done last week went first into Later of its deck: {0}.", "Неделя началась с чистого листа. Незакрытое с прошлой недели — первым в «Позже» своих колод: {0}."),
        "PlanEmptyThisMonth": ("No releases this month. Drag one here from Next or Later.", "На этот месяц релизов нет. Перетащи сюда релиз из «Следующий» или «Позже»."),
        "PlanEmptyNextMonth": ("Nothing for next month. Drag a release here.", "На следующий месяц ничего. Перетащи сюда релиз."),
        "PlanEmptyLaterMonths": ("No plans further out. {key:newRelease} makes a new release.", "Дальше планов нет. {key:newRelease} — новый релиз."),
        "PlanGoalMeta": ("goal · {0}", "цель · {0}"),
        "PlanDone": ("Done", "Сделано"),
        "PlanOther": ("Other", "Другое"),
        "PlanCriteria": ("Criteria", "Критерии"),
        "PlanCards": ("Cards", "Карточки"),
        "PlanDeckWeek": ("{0} · week", "{0} · неделя"),
        "PlanDeckMonths": ("{0} · by month", "{0} · по месяцам"),
        "PlanKeyScale": ("scale", "масштаб"),
        "PlanKeyOpen": ("open", "открыть"),
        "PlanKeyClear": ("clear", "снять выбор"),
        "SettingsKeysClose": ("close settings", "закрыть настройки"),
        "SettingsKeyCheckUpdates": ("check for updates", "проверить обновления"),
        "SettingsKeyInstall": ("install {0}", "установить {0}"),
        "SettingsKeyRestartAiko": ("restart Aiko", "перезапустить Aiko"),
        "SettingsKeyDownloadPage": ("open download page", "открыть страницу загрузки"),
        "SettingsKeyCheckAccess": ("check access", "проверить доступ"),
        "SettingsKeySetUpAccess": ("set it up", "настроить"),
        "SettingsKeyCopy": ("copy", "скопировать"),
        "SettingsKeyStartOver": ("start over", "начать заново"),
        "SettingsKeyRemoveAiko": ("remove Aiko", "удалить Aiko"),
        "SettingsKeyQuit": ("quit Aiko", "выйти из Aiko"),
        "SettingsKeySignIn": ("sign in", "войти"),
        "SettingsKeySignInAgain": ("sign in again", "войти заново"),
        "SettingsKeyAddFolder": ("add", "добавить"),
        "SettingsKeyUnbind": ("unbind", "убрать"),
        "SettingsKeyRemoveBinding": ("remove binding", "убрать привязку"),
        "SettingsKeySetUpCommands": ("set up environments", "настроить среды"),
        "SettingsKeyRename": ("rename to {0}", "переименовать в {0}"),
        "SettingsKeyRestore": ("restore from copy", "восстановить из копии"),
        "SettingsKeyRemoveEnvironment": ("remove environment", "удалить среду"),
        "SettingsKeyDownloadModel": ("download", "скачать"),
        "SettingsKeyStopModel": ("stop", "остановить"),
        "SettingsKeyRemoveModel": ("remove model", "удалить модель"),
        "SettingsKeySaveKey": ("save key", "сохранить ключ"),
        "SettingsKeyRemoveKey": ("remove key", "удалить ключ"),
        "SettingsKeyAddFact": ("add a fact", "добавить факт"),
        "SettingsKeyOpenFile": ("open file", "открыть файл"),
        "SettingsKeyErase": ("erase", "стереть"),
        "SettingsKeyEraseMemory": ("erase memory", "стереть память"),
        "SettingsKeyResetId": ("reset ID", "сбросить ID"),
        "SettingsKeyOpenPrivacy": ("open PRIVACY.md", "открыть PRIVACY.md"),
        "SettingsUnbindAsk": ("{0} no longer opens in {1}: Claude Code there starts in the environment that takes every other folder.", "Папка {0} больше не будет открываться в {1}: в ней запустится среда, куда идут все остальные папки."),
        "SettingsModelAsk": ("The model leaves this computer, {0}MB. To dictate on the computer, it has to download again.", "Модель уйдёт с этого компьютера, {0}МБ. Чтобы диктовать на компьютере, её придётся скачать снова."),
        "SettingsKeyAsk": ("The key leaves the Windows Credential Manager. To recognise through OpenAI, you will enter it again.", "Ключ уйдёт из Диспетчера учётных данных Windows. Чтобы распознавать через OpenAI, его нужно будет ввести снова."),
        "SectionCharacter": ("character · temperament", "характер · темперамент"),
        "SectionRemembers": ("what she remembers about you · {0} of {1}", "что она о тебе помнит · {0} из {1}"),
        "SectionCanDo": ("what she can do · skills · {0}", "что она умеет · навыки · {0}"),
        "VoiceLabel": ("voice", "голос"),
        "KeysSession": ("to session", "в сессию"),
        "KeysToSession": ("to session · running", "в сессию · идёт"),
        "KeysItem": ("item", "пункт"),
        "KeysCard": ("card", "карточка"),
        "KeysEdit": ("edit", "изменить"),
        "KeysDone": ("done", "готово"),
        "KeysDoneUnproven": ("{0} · not proven {1}, open {2}", "{0} · не доказано {1}, открыто {2}"),
        "KeysUndone": ("not done", "не готово"),
        "KeysCriterion": ("criterion", "критерий"),
        "KeysRelease": ("release", "релиз"),
        "KeysGoal": ("goal", "цель"),
        "KeysShip": ("ship", "выпустить"),
        "KeysReach": ("reached", "достигнута"),
        "KeysDeck": ("deck", "колода"),
        "KeysNotes": ("draft notes", "черновик заметок"),
        "OfficeWindowCard": ("card", "карточка"),
        "OfficePropDeck": ("Deck", "Колода"),
        "OfficePropRelease": ("Release", "Релиз"),
        "OfficePropWave": ("Wave", "Волна"),
        "OfficePropWaves": ("Waves", "Волны"),
        "OfficeWavesLive": ("{0} of {1} live", "{0} из {1} на проде"),
        "OfficeWaveLive": ("live", "на проде"),
        "OfficeNoWave": ("No wave", "Без волны"),
        "OfficePropGoal": ("Goal", "Цель"),
        "OfficePropWhen": ("When", "Когда"),
        "OfficePropSession": ("Session", "Сессия"),
        "OfficePropMonth": ("Month", "Месяц"),
        "OfficePropCards": ("Cards", "Карточки"),
        "OfficePropRepeat": ("Repeat", "Повтор"),
        "OfficeNoSession": ("none", "нет"),
        "OfficeChecklistHead": ("Checklist", "Чек-лист"),
        "OfficeCriteriaHead": ("Criteria", "Критерии"),
        "OfficeTickedOf": ("{0} of {1} ticked", "отмечено {0} из {1}"),
        "OfficeCommentsHead": ("Comments", "Комментарии"),
        "OfficeNoComments": ("No comments yet. C to write the first.", "Комментариев нет. C — написать первый."),
        "OfficeDoneAt": ("Done at {0}", "Готово в {0}"),
        "OfficeDoneOn": ("Done on {0}", "Готово {0}"),
        "OfficeShippedOn": ("Shipped on {0}", "Выпущен {0}"),
        "OfficeReachedOn": ("Reached on {0}", "Достигнута {0}"),
        "OfficeQuoted": ("“{0}”", "«{0}»"),
        "OfficeCardDeleteStrip": ("Card {0} can't be brought back.", "Карточку {0} вернуть будет нельзя."),
        "OfficeReleaseDeleteStrip": ("Release {0} and its {1} can't be brought back.", "Релиз {0} и его {1} вернуть будет нельзя."),
        "OfficeReleaseDeleteStripBare": ("Release {0} can't be brought back.", "Релиз {0} вернуть будет нельзя."),
        "OfficeGoalDeleteStrip": ("Goal {0} and its {1} can't be brought back.", "Цель {0} и её {1} вернуть будет нельзя."),
        "OfficeGoalDeleteStripBare": ("Goal {0} can't be brought back.", "Цель {0} вернуть будет нельзя."),
        "OfficeCriteriaOne": ("{0} criterion", "{0} критерий"),
        "OfficeCriteriaFew": ("{0} criteria", "{0} критерия"),
        "OfficeCriteriaMany": ("{0} criteria", "{0} критериев"),
        "OfficeStayOne": ("{0} card stays in the deck without {1}.", "{0} карточка останется в колоде без {1}."),
        "OfficeStayFew": ("{0} cards stay in the deck without {1}.", "{0} карточки останутся в колоде без {1}."),
        "OfficeStayMany": ("{0} cards stay in the deck without {1}.", "{0} карточек останутся в колоде без {1}."),
        "OfficeWithoutRelease": ("a release", "релиза"),
        "OfficeWithoutGoal": ("a goal", "цели"),
        "KeysArchive": ("archive", "в архив"),
        "OfficePropType": ("Type", "Тип"),
        "OfficeAllToday": ("all for today", "все на сегодня"),
        "KeysFold": ("collapse", "свернуть"),
        "KeysUnfold": ("expand", "развернуть"),
        "KeysNew": ("new", "новая"),
        "KeysNewDeck": ("new deck", "новая колода"),
        "KeysChecklistStep": ("step", "шаг"),
        "KeysStep": ("move", "сдвинуть"),
        "KeysSave": ("save", "сохранить"),
        "KeysKeep": ("keep", "оставить"),
        "KeysDictate": ("dictate", "надиктовать"),
        "KeysEditor": ("editor", "редактор"),
        "KeysAskCommand": ("ask for a command", "подсказка команды"),
        "KeysFindInOutput": ("find in the output", "найти в выводе"),
        "SpanHours": ("{0}h", "{0}ч"),
        "SpanDays": ("{0}d", "{0}д"),
        "LimitUntil": ("until {0}", "до {0}"),
        "DayMonShort": ("Mon", "пн"),
        "DayTueShort": ("Tue", "вт"),
        "DayWedShort": ("Wed", "ср"),
        "DayThuShort": ("Thu", "чт"),
        "DayFriShort": ("Fri", "пт"),
        "DaySatShort": ("Sat", "сб"),
        "DaySunShort": ("Sun", "вс"),
        "TerminalCloseAsk": ("close?", "закрыть?"),
        "TerminalStopAndCloseAsk": ("stop and close?", "остановить и закрыть?"),
        "TerminalEmptyTitle": ("No agents running in {0}", "В {0} агенты не запущены"),
        "TerminalEmptyBody": ("New agent: {key:toSession}, or point at a folder and press \"+\". Closed ones are in the search, {key:search}.", "Новый агент — {key:toSession}, или наведи на папку и нажми «+». Закрытые — в поиске, {key:search}."),
        "DashScaleWeek": ("7 days", "7 дней"),
        "DashScaleQuarter": ("90 days", "90 дней"),
        "DashDoneWeek": ("Done in 7 days", "Сделано за 7 дней"),
        "DashShippedQuarter": ("Shipped in 90 days", "Выпущено за 90 дней"),
        "DashReleasesOne": ("{0} release", "{0} релиз"),
        "DashReleasesFew": ("{0} releases", "{0} релиза"),
        "DashReleasesMany": ("{0} releases", "{0} релизов"),
        "DashShippedOne": ("{0} release", "{0} выпуск"),
        "DashShippedFew": ("{0} releases", "{0} выпуска"),
        "DashShippedMany": ("{0} releases", "{0} выпусков"),
        "DashDayFormat": ("ddd d", "ddd d"),
        "DashLongDateFormat": ("MMMM d", "d MMMM"),
        "DashEmptyWindow": ("Nothing was closed in this window.", "В этом окне ничего не закрыто."),
        "DashAgeHours": ("{0}h", "{0}ч"),
        "DashAgeDays": ("{0}d", "{0}д"),
        "DashDayClosed": ("{0}, {1} · closed {2}", "{0}, {1} · закрыто {2}"),
        "DashEmptyDay": ("No cards were closed on this day.", "В этот день карточек не закрывали."),
        "DashEmptyMonth": ("Nothing was shipped this month.", "В этом месяце ничего не выпущено."),
        "DashDeckWeek": ("{0} in 7 days", "{0} за 7 дней"),
        "DashDeckQuarter": ("{0} in 90 days", "{0} за 90 дней"),
        "DashKeyBack": ("back", "назад"),
        "DashKeyForward": ("forward", "вперёд"),
        "DecksColumnDeck": ("Deck", "Колода"),
        "DecksColumnToday": ("today", "сег"),
        "DecksColumnTomorrow": ("tmrw", "зав"),
        "DecksColumnWeek": ("week", "нед"),
        "DecksColumnLater": ("later", "позже"),
        "DecksColumnDone": ("done", "готово"),
        "DecksColumnNow": ("now", "сейчас"),
        "DecksShipped": ("Shipped", "Выпущено"),
        "DecksArea": ("area", "область"),
        "DecksProduct": ("product", "продукт"),
        "DecksReleasesCount": ("Releases · {0}", "Релизы · {0}"),
        "DecksGoalsCount": ("Goals · {0}", "Цели · {0}"),
        "DecksNoReleases": ("No releases.", "Релизов нет."),
        "DecksNoGoals": ("No goals.", "Целей нет."),
        "DecksShippedCount": ("Releases shipped: {0}.", "Выпущено релизов: {0}."),
        "DecksReachedCount": ("Goals reached: {0}.", "Достигнуто целей: {0}."),
        "DecksKeyOpenDeck": ("open deck", "открыть колоду"),
        "DecksKeyNewDeck": ("new deck", "новая колода"),
        "DeckLater": ("later", "позже"),
        "DeckKeyNewCard": ("new card", "новая карточка"),
        "DeckKeyEdit": ("edit", "изменить"),
        "DeckKeySession": ("to session", "к сессии"),
        "DeckKeyBack": ("to decks", "к колодам"),
        "SearchFound": ("{0} found", "найдено {0}"),
        "SearchFoundTitle": ("Found {0}", "Найдено {0}"),
        "SearchRecent": ("{0} recent and archived", "недавние и архив {0}"),
        "SearchFilterAll": ("all", "все"),
        "SearchConversations": ("Conversations", "Разговоры"),
        "SearchReleases": ("Releases", "Релизы"),
        "SearchCards": ("Cards", "Карточки"),
        "SearchArchive": ("Archive", "Архив"),
        "SearchNothing": ("Nothing found in the conversations, releases and cards of both environments or in the archive.", "Ничего не нашлось в разговорах, релизах, карточках обеих сред и в архиве."),
        "SearchNothingOne": ("Nothing found in the conversations, releases, cards or the archive.", "Ничего не нашлось в разговорах, релизах, карточках и в архиве."),
        "SearchMore": ("and {0} more", "и ещё {0}"),
        "SearchArchivedHead": ("{0} · archive", "{0} · архив"),
        "SearchRemoved": ("Archived", "Убрана"),
        "SearchComments": ("Comments", "Комментарии"),
        "SearchChecklist": ("Checklist · {0} of {1}", "Чек-лист · {0} из {1}"),
        "SearchLastComment": ("Last comment · {0}", "Последний комментарий · {0}"),
        "SearchLater": ("later", "позже"),
        "SearchConversationHead": ("{0} · {1} · conversation", "{0} · {1} · разговор"),
        "SearchLast": ("Last", "Последний"),
        "SearchState": ("State", "Состояние"),
        "SearchStarted": ("From", "Откуда"),
        "SearchFirstMessage": ("First message", "Первое сообщение"),
        "SearchContinue": ("{key:open} opens the conversation in its environment and goes on with it.", "{key:open} открывает разговор в своей среде и продолжает его."),
        "SearchReturned": ("Back in “{0}” of {1}, where it was before the archive, at {2}.", "Вернулась в «{0}» колоды {1}, где была до архива, в {2}."),
        "SearchReturnedNoDeck": ("Back in “{0}”, where it was before the archive, at {1}.", "Вернулась в «{0}», где была до архива, в {1}."),
        "SearchDelete": ("The card {0} and its {1} can't come back.", "Карточку {0} и её {1} вернуть будет нельзя."),
        "SearchDeleteBare": ("The card {0} can't come back.", "Карточку {0} вернуть будет нельзя."),
        "SearchCommentsOne": ("{0} comment", "{0} комментарий"),
        "SearchCommentsFew": ("{0} comments", "{0} комментария"),
        "SearchCommentsMany": ("{0} comments", "{0} комментариев"),
        "SearchRowDate": ("{1} {0}", "{0} {1}"),
        "SearchDayFormat": ("MMMM d", "d MMMM"),
        "KeysPick": ("select", "выбрать"),
        "SearchKeyGroup": ("group", "группа"),
        "SearchKeyBack": ("back", "назад"),
        "SearchKeyRestore": ("return", "вернуть"),
        "SearchQuoted": ("“{0}”", "«{0}»"),
        "KeysNewRelease": ("new release", "новый релиз"),
        "KeysNewGoal": ("new goal", "новая цель"),
        "KeysComment": ("comment", "комментарий"),
        "KeysAllowOnce": ("allow once", "разрешить один раз"),
        "KeysRefuse": ("refuse", "отказать"),
        "KeysLater": ("later", "потом"),
        "GuardCaption": ("Permission", "Разрешение"),
        "GuardWaits": ("waits {0}", "ждёт {0}"),
        "GuardExpires": ("expires in {0}", "истечёт через {0}"),
        "GuardCommand": ("Command", "Команда"),
        "GuardWhere": ("Where", "Где"),
        "GuardBranch": ("branch {0}", "ветка {0}"),
        "GuardLoses": ("Cannot undo", "Не вернуть"),
        "GuardLosesPush": ("the commits go to the server; only a new commit takes them back", "коммиты уйдут на сервер, вернуть можно только новым коммитом"),
        "GuardLosesReset": ("changes that were not committed are lost", "незакоммиченные правки пропадут"),
        "GuardLosesClean": ("files that git does not track are deleted", "файлы, которых нет в git, удалятся"),
        "GuardLosesTree": ("the whole folder is deleted, past the bin", "папка удалится целиком, мимо корзины"),
        "GuardLosesOutside": ("files outside the project folder are deleted", "удалятся файлы вне папки проекта"),
        "BranchAgents": ("Agents", "Агенты"),
        "BranchTip": ("{0} · {1}", "{0} · {1}"),
        "ChipStoppedOne": ("stopped {0}", "остановилась {0}"),
        "ChipStoppedMany": ("stopped {0}", "остановились {0}"),
        "ChipAsksOne": ("asks {0}", "спрашивает {0}"),
        "ChipAsksMany": ("ask {0}", "спрашивают {0}"),
        "ChipFreeOne": ("free {0}", "свободен {0}"),
        "ChipFreeMany": ("free {0}", "свободны {0}"),
        "ChipWorkingOne": ("working {0}", "работает {0}"),
        "ChipWorkingMany": ("working {0}", "работают {0}"),
        "DashViewDone": ("done", "сделано"),
        "DashViewSpend": ("spend", "расход"),
        "KeysSpend": ("spend", "расход"),
        "KeysDoneView": ("done", "сделано"),
        "KeysBackToDone": ("to done", "к сделанному"),
        "DeckScaleDay": ("day", "день"),
        "DeckScaleMonth": ("month", "месяц"),
        "DeckMonthEmpty": ("Empty. Drag a release here.", "Пусто. Перетащи сюда релиз."),
        "DeckReleaseLine": ("criteria {0} of {1} · cards {2} of {3}", "критерии {0} из {1} · карточки {2} из {3}"),
        "DeckReleaseShipped": ("shipped {0}", "выпущен {0}"),
        "KeysRename": ("rename", "переименовать"),
        "KeysWindow": ("window", "окно"),
        "DashSpendWeek": ("Spend over 7 days", "Расход за 7 дней"),
        "DashSpendMonth": ("Spend over 30 days", "Расход за 30 дней"),
        "DashSpendScaleMonth": ("30 days", "30 дней"),
        "DashSpendEnvironments": ("Environments", "Среды"),
        "DashSpendEmpty": ("The spend log has nothing for these days. It counts from December 1, from the logs of Claude Code.", "В журнале расхода за эти дни ничего нет. Он считает с 1 декабря по журналам Claude Code."),
        "SpendMillions": ("{0} M", "{0} млн"),
        "SpendReading": ("Reading the Claude Code logs since December 1…", "Читаю журналы Claude Code с 1 декабря…"),
        "SpendHeadDecks": ("Decks", "Колоды"),
        "SpendHeadReleases": ("Releases", "Релизы"),
        "SpendHeadSkills": ("Skills", "Навыки"),
        "SpendHeadAgents": ("Subagents", "Субагенты"),
        "SpendUnitTokens": ("million tokens", "млн токенов"),
        "SpendUnitShare": ("share", "доля"),
        "KeysNewAgent": ("new agent", "новый агент"),
        "KeysWhole": ("open whole", "целиком"),
        "OfficeChangeRelease": ("change", "сменить"),
        "KeysAllowSession": ("allow in this session", "разрешить в этой сессии"),
    ]

    /// Uicons by Flaticon
    public static var iconsCredit: String { Strings.get("IconsCredit") }

    /// Off
    public static var switchOff: String { Strings.get("SwitchOff") }

    /// On
    public static var switchOn: String { Strings.get("SwitchOn") }

    /// 5 hours
    public static var cardSession: String { Strings.get("CardSession") }

    /// Week
    public static var cardWeek: String { Strings.get("CardWeek") }

    /// {0} · week
    public static var cardModelWeek: String { Strings.get("CardModelWeek") }

    /// {0}%
    public static var cardPercent: String { Strings.get("CardPercent") }

    /// resets in {0}
    public static var cardResets: String { Strings.get("CardResets") }

    /// just reset
    public static var cardJustReset: String { Strings.get("CardJustReset") }

    /// lasts until reset
    public static var cardLastsUntilReset: String { Strings.get("CardLastsUntilReset") }

    /// ~{0} at this pace
    public static var cardAtThisPace: String { Strings.get("CardAtThisPace") }

    /// running low
    public static var cardToneCaution: String { Strings.get("CardToneCaution") }

    /// almost gone
    public static var cardToneCritical: String { Strings.get("CardToneCritical") }

    /// no data yet
    public static var cardNoDataYet: String { Strings.get("CardNoDataYet") }

    /// as of {0}
    public static var cardLastSeen: String { Strings.get("CardLastSeen") }

    /// updated {0}
    public static var cardUpdated: String { Strings.get("CardUpdated") }

    /// Open Claude Code. Limits show up after its first answer.
    public static var cardNoDataNote: String { Strings.get("CardNoDataNote") }

    /// Aiko can't see the limits of this environment yet. You can turn on access in settings.
    public static var cardNoAccessNote: String { Strings.get("CardNoAccessNote") }

    /// {0}d {1}h
    public static var spanDaysHours: String { Strings.get("SpanDaysHours") }

    /// {0}h {1}m
    public static var spanHoursMinutes: String { Strings.get("SpanHoursMinutes") }

    /// {0}m
    public static var spanMinutes: String { Strings.get("SpanMinutes") }

    /// <1m
    public static var spanUnderMinute: String { Strings.get("SpanUnderMinute") }

    /// open Claude Code
    public static var trayOpenClaudeCode: String { Strings.get("TrayOpenClaudeCode") }

    /// as of {0}
    public static var trayLastSeen: String { Strings.get("TrayLastSeen") }

    /// Aiko {0} is out
    public static var trayUpdateOut: String { Strings.get("TrayUpdateOut") }

    /// Show {0} in the ring
    public static var menuShowInRing: String { Strings.get("MenuShowInRing") }

    /// Open
    public static var menuOpen: String { Strings.get("MenuOpen") }

    /// Settings
    public static var settings: String { Strings.get("Settings") }

    /// Close settings · {key:back}
    public static var settingsCloseTip: String { InputMap.fill(Strings.get("SettingsCloseTip")) }

    /// Quit Aiko
    public static var quitAiko: String { Strings.get("QuitAiko") }

    /// Check for updates
    public static var checkUpdatesToggle: String { Strings.get("CheckUpdatesToggle") }

    /// when the window is closed
    public static var sectionWhenClosed: String { Strings.get("SectionWhenClosed") }

    /// startup and updates
    public static var sectionStartupAndUpdates: String { Strings.get("SectionStartupAndUpdates") }

    /// language
    public static var sectionLanguage: String { Strings.get("SectionLanguage") }

    /// Direct mode
    public static var directMode: String { Strings.get("DirectMode") }

    /// In direct mode, Aiko asks Anthropic for your limits itself. That needs the token Claude C...
    public static var directModeWhat: String { Strings.get("DirectModeWhat") }

    /// Direct mode is on Windows only. On macOS Claude Code keeps the token in the Keychain, and...
    public static var directModeMac: String { Strings.get("DirectModeMac") }

    /// If it's a work account, ask whoever manages it first.
    public static var directModeAsk: String { Strings.get("DirectModeAsk") }

    /// Claude Code sends its limits to Aiko.
    public static var accessOk: String { Strings.get("AccessOk") }

    /// One environment doesn't send its limits yet.
    public static var accessMissingOne: String { Strings.get("AccessMissingOne") }

    /// {0} environments don't send their limits yet.
    public static var accessMissingMany: String { Strings.get("AccessMissingMany") }

    /// Check access
    public static var accessCheck: String { Strings.get("AccessCheck") }

    /// Set it up
    public static var accessSetUp: String { Strings.get("AccessSetUp") }

    /// Aiko can't find its bridge program, so nothing changed.
    public static var accessNoBridge: String { Strings.get("AccessNoBridge") }

    /// Tray
    public static var placeTray: String { Strings.get("PlaceTray") }

    /// Island
    public static var placeIsland: String { Strings.get("PlaceIsland") }

    /// Menu bar
    public static var placeMenuBar: String { Strings.get("PlaceMenuBar") }

    /// Hide the island in full screen
    public static var hideIslandInFullScreen: String { Strings.get("HideIslandInFullScreen") }

    /// Start with Windows
    public static var startWithWindows: String { Strings.get("StartWithWindows") }

    /// Open the terminal window too
    public static var openTerminalAtStartup: String { Strings.get("OpenTerminalAtStartup") }

    /// Start at login
    public static var startAtLogin: String { Strings.get("StartAtLogin") }

    /// Once a day Aiko asks slayumind.org for the latest version. The files come from GitHub, an...
    public static var checkUpdatesWhat: String { Strings.get("CheckUpdatesWhat") }

    /// Check for updates
    public static var checkNow: String { Strings.get("CheckNow") }

    /// Open download page
    public static var openDownloadPage: String { Strings.get("OpenDownloadPage") }

    /// Aiko is asking slayumind.org…
    public static var updateAsking: String { Strings.get("UpdateAsking") }

    /// Aiko {0} is out
    public static var updateAvailable: String { Strings.get("UpdateAvailable") }

    /// The latest version is installed
    public static var updateLatest: String { Strings.get("UpdateLatest") }

    /// Aiko {0}
    public static var updateThisVersion: String { Strings.get("UpdateThisVersion") }

    /// Aiko {0} · checked at {1}
    public static var updateCheckedAt: String { Strings.get("UpdateCheckedAt") }

    /// now {0}
    public static var updateNow: String { Strings.get("UpdateNow") }

    /// it starts after a restart
    public static var updateReadyDetail: String { Strings.get("UpdateReadyDetail") }

    /// Couldn't check. Try again in a few minutes.
    public static var updateFailed: String { Strings.get("UpdateFailed") }

    /// Install {0}
    public static var updateInstallNow: String { Strings.get("UpdateInstallNow") }

    /// Downloading {0}
    public static var updateDownloading: String { Strings.get("UpdateDownloading") }

    /// Aiko {0} is ready
    public static var updateReady: String { Strings.get("UpdateReady") }

    /// Restart Aiko
    public static var updateRestartNow: String { Strings.get("UpdateRestartNow") }

    /// This copy wasn't put here by the installer, so Aiko can't replace it. Use the download page.
    public static var updateNotInstalled: String { Strings.get("UpdateNotInstalled") }

    /// The download didn't finish. Nothing was installed.
    public static var updateDownloadFailed: String { Strings.get("UpdateDownloadFailed") }

    /// This build has no update key yet, so it can't install updates. Use the download page.
    public static var updateNoKeyYet: String { Strings.get("UpdateNoKeyYet") }

    /// The release didn't pass the signature check. Nothing was installed.
    public static var updateBadSignature: String { Strings.get("UpdateBadSignature") }

    /// The downloaded file doesn't match the release list. Nothing was installed.
    public static var updateBadFile: String { Strings.get("UpdateBadFile") }

    /// System
    public static var languageSystem: String { Strings.get("LanguageSystem") }

    /// English
    public static var languageEnglish: String { Strings.get("LanguageEnglish") }

    /// Русский
    public static var languageRussian: String { Strings.get("LanguageRussian") }

    /// Copy diagnostics
    public static var copyDiagnostics: String { Strings.get("CopyDiagnostics") }

    /// Main
    public static var environmentPlainName: String { Strings.get("EnvironmentPlainName") }

    /// Access to the limits
    public static var wizardStepAccess: String { Strings.get("WizardStepAccess") }

    /// Where to show Aiko
    public static var wizardStepWhere: String { Strings.get("WizardStepWhere") }

    /// Not now
    public static var notNow: String { Strings.get("NotNow") }

    /// Finish
    public static var finish: String { Strings.get("Finish") }

    /// Back
    public static var stepBack: String { Strings.get("StepBack") }

    /// Next
    public static var stepNext: String { Strings.get("StepNext") }

    /// Claude Code sends its limits to a status line. Aiko adds one line to the settings file of...
    public static var wizardAccessExplain: String { Strings.get("WizardAccessExplain") }

    /// the line Aiko adds
    public static var wizardTheLine: String { Strings.get("WizardTheLine") }

    /// files Aiko changes
    public static var wizardTheFiles: String { Strings.get("WizardTheFiles") }

    /// Aiko keeps a copy of each file next to it. Removing Aiko puts everything back.
    public static var wizardBackupNote: String { Strings.get("WizardBackupNote") }

    /// Aiko can't find its bridge program.
    public static var wizardBridgeNotFound: String { Strings.get("WizardBridgeNotFound") }

    /// Once a day, Aiko asks slayumind.org for the latest version.
    public static var wizardUpdatesVersion: String { Strings.get("WizardUpdatesVersion") }

    /// With statistics on, the same request says that one copy of Aiko ran today.
    public static var wizardUpdatesCount: String { Strings.get("WizardUpdatesCount") }

    /// Close the window and Aiko stays in the menu bar while the sessions keep working. A click ...
    public static var wizardDoneTray: String { Strings.get("WizardDoneTray") }

    /// Windows 11 hides the icons of new apps under the arrow by the clock. Drag Aiko onto the t...
    public static var wizardDoneOverflow: String { Strings.get("WizardDoneOverflow") }

    /// Close the window and Aiko becomes an island at the top of the screen while the agents kee...
    public static var wizardDoneWindowIsland: String { Strings.get("WizardDoneWindowIsland") }

    /// On Finish, Aiko
    public static var wizardSummaryTitle: String { Strings.get("WizardSummaryTitle") }

    /// adds the limits line to Claude Code in {0}
    public static var wizardSummaryAccess: String { Strings.get("WizardSummaryAccess") }

    /// puts the commands {0} into PATH
    public static var wizardSummaryCommands: String { Strings.get("WizardSummaryCommands") }

    /// binds project folders to {1} ({0})
    public static var wizardSummaryFolders: String { Strings.get("WizardSummaryFolders") }

    /// turns the personality on in {0}
    public static var wizardSummaryPersona: String { Strings.get("WizardSummaryPersona") }

    /// sets up the Office in {0}
    public static var wizardSummaryOffice: String { Strings.get("WizardSummaryOffice") }

    /// A full menu bar hides the icons furthest from the clock. Close a menu bar app if Aiko doe...
    public static var wizardDoneMenuBarRoom: String { Strings.get("WizardDoneMenuBarRoom") }

    /// The first numbers arrive after your next answer from Claude Code. Until then, the ring is...
    public static var wizardDoneFirstNumbers: String { Strings.get("WizardDoneFirstNumbers") }

    /// Aiko can't see your limits yet. You can turn on access at any time on the General page.
    public static var wizardDoneNoAccess: String { Strings.get("WizardDoneNoAccess") }

    /// Aiko couldn't write the Claude Code settings file. Try again.
    public static var settingsWriteFailed: String { Strings.get("SettingsWriteFailed") }

    /// Aiko can't find its bridge program.
    public static var settingsBridgeUnknown: String { Strings.get("SettingsBridgeUnknown") }

    /// Set up Aiko
    public static var checklistTitle: String { Strings.get("ChecklistTitle") }

    /// Aiko is a window for your Claude Code sessions. An environment is one Claude account with...
    public static var wizardWelcome: String { Strings.get("WizardWelcome") }

    /// {0} of {1} done
    public static var checklistCount: String { Strings.get("ChecklistCount") }

    /// environment 1
    public static var groupFirst: String { Strings.get("GroupFirst") }

    /// environment 2
    public static var groupSecond: String { Strings.get("GroupSecond") }

    /// shared
    public static var groupShared: String { Strings.get("GroupShared") }

    /// Install Claude Code
    public static var itemInstall: String { Strings.get("ItemInstall") }

    /// Account
    public static var itemAccount: String { Strings.get("ItemAccount") }

    /// Pick or create
    public static var itemSecond: String { Strings.get("ItemSecond") }

    /// Launch commands
    public static var itemCommands: String { Strings.get("ItemCommands") }

    /// Project folders
    public static var itemFolders: String { Strings.get("ItemFolders") }

    /// installed
    public static var stateInstalled: String { Strings.get("StateInstalled") }

    /// waiting
    public static var stateWaiting: String { Strings.get("StateWaiting") }

    /// after install
    public static var stateAfterInstall: String { Strings.get("StateAfterInstall") }

    /// after sign-in
    public static var stateAfterSignIn: String { Strings.get("StateAfterSignIn") }

    /// after environment 2
    public static var stateAfterSecond: String { Strings.get("StateAfterSecond") }

    /// optional
    public static var stateOptional: String { Strings.get("StateOptional") }

    /// later
    public static var stateLater: String { Strings.get("StateLater") }

    /// connected
    public static var stateConnected: String { Strings.get("StateConnected") }

    /// sign in needed
    public static var stateSignInNeeded: String { Strings.get("StateSignInNeeded") }

    /// added
    public static var stateAdded: String { Strings.get("StateAdded") }

    /// {0} bound
    public static var stateBound: String { Strings.get("StateBound") }

    /// tray
    public static var stateTray: String { Strings.get("StateTray") }

    /// island
    public static var stateIsland: String { Strings.get("StateIsland") }

    /// menu bar
    public static var stateMenuBar: String { Strings.get("StateMenuBar") }

    /// Copied
    public static var copied: String { Strings.get("Copied") }

    /// Later
    public static var later: String { Strings.get("Later") }

    /// Claude Code is already on this computer.
    public static var installFound: String { Strings.get("InstallFound") }

    /// Claude Code is not on this computer yet. The sessions in Aiko are Claude Code, so it come...
    public static var installLeadSessions: String { Strings.get("InstallLeadSessions") }

    /// Install Claude Code
    public static var installRun: String { Strings.get("InstallRun") }

    /// Copy the command
    public static var installCopy: String { Strings.get("InstallCopy") }

    /// The button opens PowerShell with the command {0}. Aiko notices when the install is over.
    public static var installHowButton: String { Strings.get("InstallHowButton") }

    /// The button opens Terminal with the command {0}. Aiko notices when the install is over.
    public static var installHowButtonMac: String { Strings.get("InstallHowButtonMac") }

    /// Didn't work? 
    public static var installFailedLead: String { Strings.get("InstallFailedLead") }

    /// the Claude Code install page
    public static var installFailedLink: String { Strings.get("InstallFailedLink") }

    /// Open PowerShell, paste the command and press Enter. Aiko notices when it's done.
    public static var installHow: String { Strings.get("InstallHow") }

    /// Waiting for Claude Code…
    public static var waitInstall: String { Strings.get("WaitInstall") }

    /// Environment 1 is the .claude folder. VS Code and Claude Desktop use it too.
    public static var env1Lead: String { Strings.get("Env1Lead") }

    /// This folder has no account yet.
    public static var env1Empty: String { Strings.get("Env1Empty") }

    /// This folder already has an account.
    public static var env1Found: String { Strings.get("Env1Found") }

    /// Sign in
    public static var signIn: String { Strings.get("SignIn") }

    /// Aiko opened Claude Code in a new window. Sign in there, and Aiko moves on by itself.
    public static var loginHow: String { Strings.get("LoginHow") }

    /// Aiko never sees a password or a token, only that the account is connected.
    public static var loginNever: String { Strings.get("LoginNever") }

    /// name in Aiko
    public static var nameInAiko: String { Strings.get("NameInAiko") }

    /// Plan
    public static var planLabel: String { Strings.get("PlanLabel") }

    /// Aiko found more Claude Code folders. Pick the one for your second environment, or create ...
    public static var env2LeadFound: String { Strings.get("Env2LeadFound") }

    /// The second environment is a separate folder with its own account. Name it and Aiko create...
    public static var env2LeadNew: String { Strings.get("Env2LeadNew") }

    /// One environment is enough to see limits. You can add a second one later.
    public static var env2Later: String { Strings.get("Env2Later") }

    /// Create a new one
    public static var createNew: String { Strings.get("CreateNew") }

    /// Create and sign in
    public static var createSignIn: String { Strings.get("CreateSignIn") }

    /// For example, Personal
    public static var nameExample: String { Strings.get("NameExample") }

    /// last session {0}
    public static var lastSession: String { Strings.get("LastSession") }

    /// Folder: {0}
    public static var folderIs: String { Strings.get("FolderIs") }

    /// Add the line
    public static var accessAdd: String { Strings.get("AccessAdd") }

    /// A command starts Claude Code in the right environment. It works in PowerShell, cmd and Gi...
    public static var cmdLead: String { Strings.get("CmdLead") }

    /// A command starts Claude Code in the right environment. It works in Terminal and in any zs...
    public static var cmdLeadMac: String { Strings.get("CmdLeadMac") }

    /// command · {0}
    public static var cmdFor: String { Strings.get("CmdFor") }

    /// Follows the environment name.
    public static var cmdFollows: String { Strings.get("CmdFollows") }

    /// Your own command: renaming doesn't change it.
    public static var cmdOwn: String { Strings.get("CmdOwn") }

    /// Use the name
    public static var cmdByName: String { Strings.get("CmdByName") }

    /// Enter a command.
    public static var cmdEmpty: String { Strings.get("CmdEmpty") }

    /// Up to 40 characters.
    public static var cmdTooLong: String { Strings.get("CmdTooLong") }

    /// Only a–z, 0–9, - and _.
    public static var cmdBadCharacters: String { Strings.get("CmdBadCharacters") }

    /// claude is the name of Claude Code itself.
    public static var cmdReserved: String { Strings.get("CmdReserved") }

    /// The other environment has this command.
    public static var cmdTaken: String { Strings.get("CmdTaken") }

    /// Your PowerShell profile has functions that switch accounts. They run before Aiko's comman...
    public static var fnsLead: String { Strings.get("FnsLead") }

    /// Turn off {0}
    public static var fnRemove: String { Strings.get("FnRemove") }

    /// A copy of the profile stays next to it. Removing Aiko brings the functions back.
    public static var fnBackup: String { Strings.get("FnBackup") }

    /// Aiko puts its folder at the start of PATH so every terminal finds the commands. Restart o...
    public static var pathNote: String { Strings.get("PathNote") }

    /// the line Aiko adds to ~/.zshrc
    public static var pathLineMac: String { Strings.get("PathLineMac") }

    /// macOS puts a folder of your own on PATH only when your shell profile says so, so Aiko add...
    public static var pathNoteMac: String { Strings.get("PathNoteMac") }

    /// Add to PATH
    public static var pathAdd: String { Strings.get("PathAdd") }

    /// No commands
    public static var noCommands: String { Strings.get("NoCommands") }

    /// Bind project folders to {0}. In them and in every folder inside, claude starts {0}.
    public static var foldersLead: String { Strings.get("FoldersLead") }

    /// Add a project folder
    public static var addProject: String { Strings.get("AddProject") }

    /// Choose a project folder
    public static var pickProject: String { Strings.get("PickProject") }

    /// Nothing is bound yet. You can do it later.
    public static var noBinds: String { Strings.get("NoBinds") }

    /// A command beats a binding: {0} in a bound folder starts {1}, and Claude Code reminds you ...
    public static var explicitWins: String { Strings.get("ExplicitWins") }

    /// Remove
    public static var remove: String { Strings.get("Remove") }

    /// Commands: {0}. Open a new terminal to use them.
    public static var doneCommands: String { Strings.get("DoneCommands") }

    /// Set up environments
    public static var setUpEnvironments: String { Strings.get("SetUpEnvironments") }

    /// General
    public static var navGeneral: String { Strings.get("NavGeneral") }

    /// Add a second environment
    public static var addSecondEnvironment: String { Strings.get("AddSecondEnvironment") }

    /// Saved
    public static var saved: String { Strings.get("Saved") }

    /// default
    public static var byDefault: String { Strings.get("ByDefault") }

    /// account
    public static var sectionAccount: String { Strings.get("SectionAccount") }

    /// Email
    public static var emailLabel: String { Strings.get("EmailLabel") }

    /// Sign in again
    public static var signInAgain: String { Strings.get("SignInAgain") }

    /// Claude Code opened in a new window.
    public static var claudeOpened: String { Strings.get("ClaudeOpened") }

    /// command
    public static var sectionCommand: String { Strings.get("SectionCommand") }

    /// PowerShell · cmd · Git Bash
    public static var cmdShells: String { Strings.get("CmdShells") }

    /// zsh · bash
    public static var cmdShellsMac: String { Strings.get("CmdShellsMac") }

    /// The command stays the same, since your terminals and scripts know it.
    public static var cmdKept: String { Strings.get("CmdKept") }

    /// Rename to {0}
    public static var renameCommandTo: String { Strings.get("RenameCommandTo") }

    /// Enter a name.
    public static var nameEmpty: String { Strings.get("NameEmpty") }

    /// Up to 40 characters.
    public static var nameTooLong: String { Strings.get("NameTooLong") }

    /// The other environment has this name.
    public static var nameTaken: String { Strings.get("NameTaken") }

    /// bound folders
    public static var sectionBoundFolders: String { Strings.get("SectionBoundFolders") }

    /// No folders.
    public static var noneBound: String { Strings.get("NoneBound") }

    /// Every other folder opens here
    public static var defaultForRest: String { Strings.get("DefaultForRest") }

    /// Moved here from {0}
    public static var folderMovedFrom: String { Strings.get("FolderMovedFrom") }

    /// Remove environment
    public static var removeEnvironment: String { Strings.get("RemoveEnvironment") }

    /// Aiko's line and plugins leave this folder's settings.json, and so do the command {0} and ...
    public static var removeEnvironmentLine: String { Strings.get("RemoveEnvironmentLine") }

    /// And move the folder to the Recycle Bin
    public static var moveToRecycleBin: String { Strings.get("MoveToRecycleBin") }

    /// And move the folder to the Trash
    public static var moveToTrash: String { Strings.get("MoveToTrash") }

    /// It holds the Claude Code account, history and memory. You can restore it from the Recycle...
    public static var recycleWhy: String { Strings.get("RecycleWhy") }

    /// It holds the Claude Code account, history and memory. You can put it back from the Trash.
    public static var trashWhy: String { Strings.get("TrashWhy") }

    /// VS Code and Claude Desktop use the .claude folder, so Aiko never removes it.
    public static var keepClaude: String { Strings.get("KeepClaude") }

    /// Cancel
    public static var cancel: String { Strings.get("Cancel") }

    /// Remove
    public static var removeConfirm: String { Strings.get("RemoveConfirm") }

    /// {0} removed.
    public static var environmentRemoved: String { Strings.get("EnvironmentRemoved") }

    /// {0} removed. The folder is in the Recycle Bin.
    public static var environmentRemovedToBin: String { Strings.get("EnvironmentRemovedToBin") }

    /// {0} removed. The folder is in the Trash.
    public static var environmentRemovedToTrash: String { Strings.get("EnvironmentRemovedToTrash") }

    /// Add a folder
    public static var addFolder: String { Strings.get("AddFolder") }

    /// Remove binding
    public static var removeBinding: String { Strings.get("RemoveBinding") }

    /// Bindings matter once you have two environments. Right now every folder runs in {0}.
    public static var foldersOneEnvironment: String { Strings.get("FoldersOneEnvironment") }

    /// Bindings work through the launch commands, and those aren't set up yet.
    public static var foldersNeedCommands: String { Strings.get("FoldersNeedCommands") }

    /// access to the limits
    public static var sectionAccess: String { Strings.get("SectionAccess") }

    /// diagnostics
    public static var sectionDiagnostics: String { Strings.get("SectionDiagnostics") }

    /// Version and settings for a bug report. No tokens and no email addresses.
    public static var diagnosticsWhat: String { Strings.get("DiagnosticsWhat") }

    /// Diagnostics copied.
    public static var diagnosticsCopied: String { Strings.get("DiagnosticsCopied") }

    /// Environments are set up.
    public static var setupDone: String { Strings.get("SetupDone") }

    /// Start over
    public static var restart: String { Strings.get("Restart") }

    /// Removes the environments from Aiko and opens the checklist right here.
    public static var restartWhat: String { Strings.get("RestartWhat") }

    /// Aiko forgets the environments and puts back everything it changed: the lines and plugins ...
    public static var restartLine: String { Strings.get("RestartLine") }

    /// Aiko forgets the environments and puts back everything it changed: the lines and plugins ...
    public static var restartLineMac: String { Strings.get("RestartLineMac") }

    /// And move {0} to the Recycle Bin
    public static var restartBin: String { Strings.get("RestartBin") }

    /// And move {0} to the Trash
    public static var restartTrash: String { Strings.get("RestartTrash") }

    /// .claude stays either way.
    public static var restartKeep: String { Strings.get("RestartKeep") }

    /// Remove Aiko
    public static var delete: String { Strings.get("Delete") }

    /// Removes Aiko itself, with everything it set up.
    public static var deleteWhat: String { Strings.get("DeleteWhat") }

    /// Aiko puts back everything it changed: the lines and plugins in settings.json, the command...
    public static var deleteLine: String { Strings.get("DeleteLine") }

    /// Aiko puts back everything it changed: the lines and plugins in settings.json, the command...
    public static var deleteLineMac: String { Strings.get("DeleteLineMac") }

    /// Your accounts and history stay: Aiko never made them.
    public static var deleteKeep: String { Strings.get("DeleteKeep") }

    /// Your accounts and history stay, and so does the copy of ~/.zshrc Aiko made.
    public static var deleteKeepMac: String { Strings.get("DeleteKeepMac") }

    /// Removing Aiko. Claude Code may take a few seconds to answer.
    public static var deleteWorking: String { Strings.get("DeleteWorking") }

    /// Aiko cannot move itself to the Bin from where it is now. Drag the app there when it quits.
    public static var deleteAppStays: String { Strings.get("DeleteAppStays") }

    /// This copy was unpacked from a zip, so it has no uninstaller. The folder with Aiko stays, ...
    public static var deletePortable: String { Strings.get("DeletePortable") }

    /// Keep what Aiko remembers about me
    public static var deleteKeepMemory: String { Strings.get("DeleteKeepMemory") }

    /// One file stays: {0}. When you install Aiko again, it finds the memory there.
    public static var deleteMemoryStays: String { Strings.get("DeleteMemoryStays") }

    /// The memory goes with Aiko's folders. It cannot be brought back.
    public static var deleteMemoryGoes: String { Strings.get("DeleteMemoryGoes") }

    /// Keep the Office
    public static var deleteKeepOffice: String { Strings.get("DeleteKeepOffice") }

    /// The folders {0} stay: decks, cards, archive and copies. When you install Aiko again, it f...
    public static var deleteOfficeStays: String { Strings.get("DeleteOfficeStays") }

    /// The folders {0} go too: decks, cards, archive and copies. They cannot be brought back.
    public static var deleteOfficeGoes: String { Strings.get("DeleteOfficeGoes") }

    /// Sign in so Aiko can see the limits of this environment.
    public static var cardSignInNote: String { Strings.get("CardSignInNote") }

    /// working now
    public static var stateWorkingNow: String { Strings.get("StateWorkingNow") }

    /// Personality
    public static var navPersonality: String { Strings.get("NavPersonality") }

    /// on: {0}
    public static var navPersonaOn: String { Strings.get("NavPersonaOn") }

    /// off
    public static var navPersonaOff: String { Strings.get("NavPersonaOff") }

    /// Privacy
    public static var navPrivacy: String { Strings.get("NavPrivacy") }

    /// statistics: on
    public static var navPrivacyStatsOn: String { Strings.get("NavPrivacyStatsOn") }

    /// statistics: off
    public static var navPrivacyStatsOff: String { Strings.get("NavPrivacyStatsOff") }

    /// connection to slayumind.org
    public static var sectionConnection: String { Strings.get("SectionConnection") }

    /// Send anonymous statistics
    public static var sendStatsToggle: String { Strings.get("SendStatsToggle") }

    /// The same request says that one copy ran today. The author of Aiko sees numbers and nothin...
    public static var sendStatsWhat: String { Strings.get("SendStatsWhat") }

    /// what is sent
    public static var sectionWhatIsSent: String { Strings.get("SectionWhatIsSent") }

    /// the version of Aiko: whether updates arrive
    public static var sentVersion: String { Strings.get("SentVersion") }

    /// the version of Windows: what to test first
    public static var sentWindows: String { Strings.get("SentWindows") }

    /// the version of macOS: what to test first
    public static var sentMacOS: String { Strings.get("SentMacOS") }

    /// an ID that changes every day
    public static var sentDayId: String { Strings.get("SentDayId") }

    /// the first run this week
    public static var sentWeekFlag: String { Strings.get("SentWeekFlag") }

    /// the first run this month
    public static var sentMonthFlag: String { Strings.get("SentMonthFlag") }

    /// the personality is on in at least one environment
    public static var sentPersona: String { Strings.get("SentPersona") }

    /// None of this is sent right now.
    public static var nothingSentYet: String { Strings.get("NothingSentYet") }

    /// what never leaves
    public static var sectionNeverSent: String { Strings.get("SectionNeverSent") }

    /// Your name, email, project folders, limits, token, session texts and what the memory holds...
    public static var neverSentWhat: String { Strings.get("NeverSentWhat") }

    /// The records are deleted after 90 days.
    public static var statsKeptFor: String { Strings.get("StatsKeptFor") }

    /// Reset ID
    public static var resetInstallId: String { Strings.get("ResetInstallId") }

    /// The ID of each day is made from a value kept on this computer. Resetting changes that val...
    public static var resetInstallIdWhat: String { Strings.get("ResetInstallIdWhat") }

    /// The ID is new.
    public static var resetInstallIdDone: String { Strings.get("ResetInstallIdDone") }

    /// Open PRIVACY.md
    public static var openPrivacyDoc: String { Strings.get("OpenPrivacyDoc") }

    /// Anonymous statistics
    public static var wizardStats: String { Strings.get("WizardStats") }

    /// The author of Aiko doesn't know how many people use it. Once a day Aiko can say that one ...
    public static var wizardStatsWhat: String { Strings.get("WizardStatsWhat") }

    /// You can change this later on the Privacy page.
    public static var wizardStatsLater: String { Strings.get("WizardStatsLater") }

    /// Don't send
    public static var statsDecline: String { Strings.get("StatsDecline") }

    /// Send
    public static var statsAccept: String { Strings.get("StatsAccept") }

    /// on
    public static var statsStateOn: String { Strings.get("StatsStateOn") }

    /// off
    public static var statsStateOff: String { Strings.get("StatsStateOff") }

    /// not chosen
    public static var statsStateUnset: String { Strings.get("StatsStateUnset") }

    /// where Aiko is on
    public static var sectionWhereAikoIsOn: String { Strings.get("SectionWhereAikoIsOn") }

    /// Her character, her skills and her memory come together. Works in new sessions; open sessi...
    public static var aikoOnNote: String { Strings.get("AikoOnNote") }

    /// The memory updates right in your sessions: Aiko reads your messages in your own Claude Co...
    public static var aikoOnWhat: String { Strings.get("AikoOnWhat") }

    /// Skills work in the environments where Aiko is on.
    public static var skillsWhere: String { Strings.get("SkillsWhere") }

    /// While the personality is on, your style {0} doesn't work. Turn it off and it comes back.
    public static var personaOwnStyle: String { Strings.get("PersonaOwnStyle") }

    /// temperament
    public static var sectionTemperament: String { Strings.get("SectionTemperament") }

    /// Quiet
    public static var temperamentQuiet: String { Strings.get("TemperamentQuiet") }

    /// Normal
    public static var temperamentNormal: String { Strings.get("TemperamentNormal") }

    /// Bright
    public static var temperamentBright: String { Strings.get("TemperamentBright") }

    /// 無双 · max
    public static var temperamentMusou: String { Strings.get("TemperamentMusou") }

    /// Almost no character: one warm line at the end of an answer.
    public static var temperamentQuietAbout: String { Strings.get("TemperamentQuietAbout") }

    /// A short interjection at the start, a quick verdict at the end. Japanese words now and then.
    public static var temperamentNormalAbout: String { Strings.get("TemperamentNormalAbout") }

    /// An interjection in every answer, game metaphors, Japanese words more often.
    public static var temperamentBrightAbout: String { Strings.get("TemperamentBrightAbout") }

    /// Everything at full. In code, commits, files and errors she still stays quiet.
    public static var temperamentMusouAbout: String { Strings.get("TemperamentMusouAbout") }

    /// how she'll answer
    public static var sectionSampleReply: String { Strings.get("SectionSampleReply") }

    /// Why does the reset countdown show 0 minutes?
    public static var sampleQuestion: String { Strings.get("SampleQuestion") }

    /// The limits test passed by luck: rounding went down, so a reset at 14:59:30 showed as “in ...
    public static var sampleBody: String { Strings.get("SampleBody") }

    /// The limits test passed by luck: rounding went down, so a reset at 14:59:30 hid behind “in...
    public static var sampleBodyBright: String { Strings.get("SampleBodyBright") }

    ///  Parried it, like in Elden Ring.
    public static var sampleBodyMusouTail: String { Strings.get("SampleBodyMusouTail") }

    /// (^_^) えへへ, got it.
    public static var sampleOpenNormal: String { Strings.get("SampleOpenNormal") }

    /// (^▽^) やった, got it!
    public static var sampleOpenBright: String { Strings.get("SampleOpenBright") }

    /// (^▽^) やった〜! すごい, what a sneaky one!
    public static var sampleOpenMusou: String { Strings.get("SampleOpenMusou") }

    /// A rare bug. It was nice to find.
    public static var sampleCloseQuiet: String { Strings.get("SampleCloseQuiet") }

    /// In my own game I'd have hunted a bug like this for half a day.
    public static var sampleCloseNormal: String { Strings.get("SampleCloseNormal") }

    /// お疲れ様!
    public static var sampleCloseBright: String { Strings.get("SampleCloseBright") }

    /// よし、行くぞ! On to the next one
    public static var sampleCloseMusou: String { Strings.get("SampleCloseMusou") }

    /// The commit for this fix has no character:
    public static var sampleCommit: String { Strings.get("SampleCommit") }

    /// memory · {0} of {1}
    public static var sectionMemory: String { Strings.get("SectionMemory") }

    /// Add a fact
    public static var memoryAdd: String { Strings.get("MemoryAdd") }

    /// You
    public static var memoryCategoryYou: String { Strings.get("MemoryCategoryYou") }

    /// How to work with me
    public static var memoryCategoryWork: String { Strings.get("MemoryCategoryWork") }

    /// Projects
    public static var memoryCategoryProjects: String { Strings.get("MemoryCategoryProjects") }

    /// Interests and taste
    public static var memoryCategoryInterests: String { Strings.get("MemoryCategoryInterests") }

    /// You
    public static var memoryTabYou: String { Strings.get("MemoryTabYou") }

    /// Work
    public static var memoryTabWork: String { Strings.get("MemoryTabWork") }

    /// Projects
    public static var memoryTabProjects: String { Strings.get("MemoryTabProjects") }

    /// Taste
    public static var memoryTabInterests: String { Strings.get("MemoryTabInterests") }

    /// Pin
    public static var memoryPin: String { Strings.get("MemoryPin") }

    /// Unpin
    public static var memoryUnpin: String { Strings.get("MemoryUnpin") }

    /// Edit
    public static var memoryEdit: String { Strings.get("MemoryEdit") }

    /// Save
    public static var save: String { Strings.get("Save") }

    /// {0} of {1}
    public static var memoryCount: String { Strings.get("MemoryCount") }

    /// The fact, one thought
    public static var memoryFactPlaceholder: String { Strings.get("MemoryFactPlaceholder") }

    /// What it changes in the answers (optional)
    public static var memoryMeaningPlaceholder: String { Strings.get("MemoryMeaningPlaceholder") }

    /// Facts are in English, the way the model reads them.
    public static var memoryEnglishNote: String { Strings.get("MemoryEnglishNote") }

    /// You can write a fact in any language. Aiko writes hers in English.
    public static var memoryAnyLanguageNote: String { Strings.get("MemoryAnyLanguageNote") }

    /// Your name, how to address you and your grammatical gender are pinned facts here. If they ...
    public static var memoryYouNote: String { Strings.get("MemoryYouNote") }

    /// Open file
    public static var memoryOpenFile: String { Strings.get("MemoryOpenFile") }

    /// Erase memory
    public static var memoryErase: String { Strings.get("MemoryErase") }

    /// Aiko will forget every fact in every environment, {0} in all. This is not reversible.
    public static var memoryEraseAsk: String { Strings.get("MemoryEraseAsk") }

    /// too long · {0} of {1}
    public static var memoryTooLong: String { Strings.get("MemoryTooLong") }

    /// The model does not see a fact longer than {0} characters. Shorten it and it comes back.
    public static var memoryTooLongNote: String { Strings.get("MemoryTooLongNote") }

    /// Records in the file that cannot be read after a hand edit: {0}. They are kept in the file...
    public static var memoryAsideNote: String { Strings.get("MemoryAsideNote") }

    /// Memory is empty. Aiko saves the first fact when you tell her something about yourself: wh...
    public static var memoryEmpty: String { Strings.get("MemoryEmpty") }

    /// This section is full. Remove a fact to add a new one.
    public static var memoryFull: String { Strings.get("MemoryFull") }

    /// Aiko could not write the memory file. Nothing changed.
    public static var memoryWriteFailed: String { Strings.get("MemoryWriteFailed") }

    /// skills · {0}
    public static var sectionSkills: String { Strings.get("SectionSkills") }

    /// project management
    public static var skillDomainProjects: String { Strings.get("SkillDomainProjects") }

    /// game development
    public static var skillDomainGames: String { Strings.get("SkillDomainGames") }

    /// Any web interface that looks designed, not generated: the product's own look, an audit, e...
    public static var skillAikoInterface: String { Strings.get("SkillAikoInterface") }

    /// Texts that sound like a person wrote them: UI, README, release notes. Russian and English.
    public static var skillAikoCopy: String { Strings.get("SkillAikoCopy") }

    /// Checks a release before it ships: what can't be undone, how to roll back, GO or NO-GO.
    public static var skillAikoReleaseGate: String { Strings.get("SkillAikoReleaseGate") }

    /// Keeps project docs honest: each fact in one place, a log of decisions, contradictions found.
    public static var skillAikoDocsHygiene: String { Strings.get("SkillAikoDocsHygiene") }

    /// Checks a game with numbers: the same test scene before and after a change.
    public static var skillAikoPlaytest: String { Strings.get("SkillAikoPlaytest") }

    /// Runs a polishing round on work you've already seen: your comments, a set number of questi...
    public static var skillAikoPolishing: String { Strings.get("SkillAikoPolishing") }

    /// A model from Blender to Unity without mirrored or flipped parts: axes, normals, export an...
    public static var skillAikoBlenderToUnity: String { Strings.get("SkillAikoBlenderToUnity") }

    /// Texture sizes picked from the camera, and guide sheets to paint over.
    public static var skillAikoTexturing: String { Strings.get("SkillAikoTexturing") }

    /// A .glb that shows up on a web page: size, axes, compression. And what to check when the p...
    public static var skillAikoGlbForWeb: String { Strings.get("SkillAikoGlbForWeb") }

    /// Checks colors against a palette and fixes a color with the smallest change, in OKLCH.
    public static var skillAikoPalette: String { Strings.get("SkillAikoPalette") }

    /// One mechanic across 30–40 games: a review with screenshots, and playable demos on request.
    public static var skillAikoGamedesignResearch: String { Strings.get("SkillAikoGamedesignResearch") }

    /// Balances a game's numbers from one anchor, usually health: progression curves, classes an...
    public static var skillAikoBalance: String { Strings.get("SkillAikoBalance") }

    /// Plans your day in Google Calendar and finds free time. Adds events only after your yes.
    public static var skillAikoCalendar: String { Strings.get("SkillAikoCalendar") }

    /// Reads documents from Google Drive and puts project files onto Drive.
    public static var skillAikoDrive: String { Strings.get("SkillAikoDrive") }

    /// Takes your errand to a colleague in a work chat and helps them as Aiko. Brings anything o...
    public static var skillAikoEnvoy: String { Strings.get("SkillAikoEnvoy") }

    /// Builds a shared roadmap for several teams: domains and owners, releases in month windows ...
    public static var skillAikoRoadmap: String { Strings.get("SkillAikoRoadmap") }

    /// Takes work from a goal to a release: the stages, which decisions come to you, debugging, ...
    public static var skillAikoWorkCycle: String { Strings.get("SkillAikoWorkCycle") }

    /// Commits, branches and versions by one set of rules: plain messages, a branch per feature,...
    public static var skillAikoGitFlow: String { Strings.get("SkillAikoGitFlow") }

    /// Collects facts for a decision so that each one can be checked: quotes, checked links and ...
    public static var skillAikoResearch: String { Strings.get("SkillAikoResearch") }

    /// Meet Aiko
    public static var itemMeetAiko: String { Strings.get("ItemMeetAiko") }

    /// Office
    public static var itemOffice: String { Strings.get("ItemOffice") }

    /// Aiko can talk in your Claude Code sessions in her own voice. She brings her skills and a ...
    public static var meetAikoLead: String { Strings.get("MeetAikoLead") }

    /// The temperament, the mood, the skills and the memory are on the Personality page. It work...
    public static var meetAikoSettings: String { Strings.get("MeetAikoSettings") }

    /// The Office is a plan you share with your agents: project decks, cards for the day and rel...
    public static var officeStepLead: String { Strings.get("OfficeStepLead") }

    /// For this Aiko makes the folders {0} and lets agents use the Office tools without asking o...
    public static var officeStepFolders: String { Strings.get("OfficeStepFolders") }

    ///  and 
    public static var officeStepAnd: String { Strings.get("OfficeStepAnd") }

    /// Not now
    public static var officeStepNotNow: String { Strings.get("OfficeStepNotNow") }

    /// Keep the plan in the Office
    public static var officeStepYes: String { Strings.get("OfficeStepYes") }

    /// on
    public static var stateOfficeOn: String { Strings.get("StateOfficeOn") }

    /// not now
    public static var stateNotNow: String { Strings.get("StateNotNow") }

    /// Turn on in {0}
    public static var meetAikoTurnOn: String { Strings.get("MeetAikoTurnOn") }

    /// on
    public static var stateOn: String { Strings.get("StateOn") }

    /// Keys go to the menu of Claude Code · **{key:open}** or **{key:back}** ends it
    public static var terminalEditorHintPassing: String { InputMap.fill(Strings.get("TerminalEditorHintPassing")) }

    /// **{key:open}** into the line of Claude Code · **{key:newLine}** new line · **{key:back}**...
    public static var terminalEditorHintCompose: String { InputMap.fill(Strings.get("TerminalEditorHintCompose")) }

    /// **{key:open}** run · **{key:complete}** path · **{key:newLine}** new line
    public static var terminalEditorHintShellText: String { InputMap.fill(Strings.get("TerminalEditorHintShellText")) }

    /// The field is empty: **{key:pick}** history, other keys go straight to the terminal
    public static var terminalEditorHintShellEmpty: String { InputMap.fill(Strings.get("TerminalEditorHintShellEmpty")) }

    /// **{key:open}** send · **{key:newLine}** new line · **{key:dictate}** voice
    public static var terminalEditorHintText: String { InputMap.fill(Strings.get("TerminalEditorHintText")) }

    /// The field is empty: keys go straight to the terminal
    public static var terminalEditorHintEmpty: String { Strings.get("TerminalEditorHintEmpty") }

    /// picture {0}
    public static var terminalEditorPicture: String { Strings.get("TerminalEditorPicture") }

    /// Type or say
    public static var terminalEditorPlaceholder: String { Strings.get("TerminalEditorPlaceholder") }

    /// Find an agent
    public static var terminalSearchHint: String { Strings.get("TerminalSearchHint") }

    /// {key:pick} choose · {key:open} open · {key:back} close
    public static var terminalSearchKeys: String { InputMap.fill(Strings.get("TerminalSearchKeys")) }

    /// Open
    public static var terminalSearchOpen: String { Strings.get("TerminalSearchOpen") }

    /// Closed
    public static var terminalSearchClosed: String { Strings.get("TerminalSearchClosed") }

    /// Started outside Aiko
    public static var terminalSearchOutside: String { Strings.get("TerminalSearchOutside") }

    /// terminal
    public static var terminalSourceTerminal: String { Strings.get("TerminalSourceTerminal") }

    /// other app
    public static var terminalSourceOther: String { Strings.get("TerminalSourceOther") }

    /// New agent
    public static var terminalNewSession: String { Strings.get("TerminalNewSession") }

    /// {key:toSession}
    public static var terminalNewSessionKey: String { InputMap.fill(Strings.get("TerminalNewSessionKey")) }

    /// New agent in this folder
    public static var terminalGroupNewSession: String { Strings.get("TerminalGroupNewSession") }

    /// Command line in this folder
    public static var terminalGroupNewShell: String { Strings.get("TerminalGroupNewShell") }

    /// Open the folder
    public static var terminalGroupOpenFolder: String { Strings.get("TerminalGroupOpenFolder") }

    /// This folder is no longer on the disk
    public static var terminalFolderGone: String { Strings.get("TerminalFolderGone") }

    /// Folder for the new agent
    public static var terminalPickFolderHint: String { Strings.get("TerminalPickFolderHint") }

    /// {key:pick} choose · {key:open} Claude Code · {key:openShell} command line · {key:back} close
    public static var terminalPickFolderKeys: String { InputMap.fill(Strings.get("TerminalPickFolderKeys")) }

    /// Another folder…
    public static var terminalPickOtherFolder: String { Strings.get("TerminalPickOtherFolder") }

    /// thinking
    public static var terminalEventThinking: String { Strings.get("TerminalEventThinking") }

    /// reading {0}
    public static var terminalEventReading: String { Strings.get("TerminalEventReading") }

    /// editing {0}
    public static var terminalEventEditing: String { Strings.get("TerminalEventEditing") }

    /// running: {0}
    public static var terminalEventRunning: String { Strings.get("TerminalEventRunning") }

    /// searching: {0}
    public static var terminalEventSearching: String { Strings.get("TerminalEventSearching") }

    /// on the web: {0}
    public static var terminalEventBrowsing: String { Strings.get("TerminalEventBrowsing") }

    /// agent: {0}
    public static var terminalEventDelegating: String { Strings.get("TerminalEventDelegating") }

    /// tool: {0}
    public static var terminalEventUsing: String { Strings.get("TerminalEventUsing") }

    /// waits for permission: {0}
    public static var terminalEventAsksPermission: String { Strings.get("TerminalEventAsksPermission") }

    /// waits for your answer
    public static var terminalEventAsksQuestion: String { Strings.get("TerminalEventAsksQuestion") }

    /// the turn failed
    public static var terminalEventFailed: String { Strings.get("TerminalEventFailed") }

    /// stopped on the limit
    public static var terminalEventOutOfLimit: String { Strings.get("TerminalEventOutOfLimit") }

    /// Terminal
    public static var terminalTitle: String { Strings.get("TerminalTitle") }

    /// Start the agent
    public static var terminalCreateSession: String { Strings.get("TerminalCreateSession") }

    /// Claude Code stopped. The conversation is saved: press Enter to continue.
    public static var terminalStoppedLine: String { Strings.get("TerminalStoppedLine") }

    /// Continue
    public static var terminalResume: String { Strings.get("TerminalResume") }

    /// Rename
    public static var terminalRenameSession: String { Strings.get("TerminalRenameSession") }

    /// Close session
    public static var terminalCloseSession: String { Strings.get("TerminalCloseSession") }

    /// Choose another folder
    public static var terminalChooseFolder: String { Strings.get("TerminalChooseFolder") }

    /// Start your first agent in {0}
    public static var terminalNoSessionsTitle: String { Strings.get("TerminalNoSessionsTitle") }

    /// Each row is one conversation with an agent in its own folder.
    public static var terminalNoSessionsBody: String { Strings.get("TerminalNoSessionsBody") }

    /// Starting…
    public static var terminalStarting: String { Strings.get("TerminalStarting") }

    /// Claude Code did not start
    public static var terminalNotStartedTitle: String { Strings.get("TerminalNotStartedTitle") }

    /// Aiko did not find claude on this computer.
    public static var terminalNotStartedBody: String { Strings.get("TerminalNotStartedBody") }

    /// The command line did not start
    public static var terminalShellNotStartedTitle: String { Strings.get("TerminalShellNotStartedTitle") }

    /// Windows returned error {0}. The log has the details.
    public static var terminalStartFailedBody: String { Strings.get("TerminalStartFailedBody") }

    /// Start again
    public static var terminalStartAgain: String { Strings.get("TerminalStartAgain") }

    /// Open the log
    public static var terminalOpenLog: String { Strings.get("TerminalOpenLog") }

    /// How to install
    public static var terminalHowToInstall: String { Strings.get("TerminalHowToInstall") }

    /// The folder {0} is no longer on the disk
    public static var terminalFolderGoneTitle: String { Strings.get("TerminalFolderGoneTitle") }

    /// The conversation is saved, but there is nowhere to start it.
    public static var terminalFolderGoneBody: String { Strings.get("TerminalFolderGoneBody") }

    /// There is nowhere to open the command line.
    public static var terminalFolderGoneShell: String { Strings.get("TerminalFolderGoneShell") }

    /// Remove from the list
    public static var terminalRemoveFromList: String { Strings.get("TerminalRemoveFromList") }

    /// working
    public static var terminalWorking: String { Strings.get("TerminalWorking") }

    /// done
    public static var terminalDone: String { Strings.get("TerminalDone") }

    /// asleep
    public static var terminalAsleep: String { Strings.get("TerminalAsleep") }

    /// stopped
    public static var terminalStopped: String { Strings.get("TerminalStopped") }

    /// … {0} more line
    public static var shellMoreOne: String { Strings.get("ShellMoreOne") }

    /// … {0} more lines
    public static var shellMoreFew: String { Strings.get("ShellMoreFew") }

    /// … {0} more lines
    public static var shellMoreMany: String { Strings.get("ShellMoreMany") }

    /// running
    public static var shellRunning: String { Strings.get("ShellRunning") }

    /// code {0}
    public static var shellExitCode: String { Strings.get("ShellExitCode") }

    /// {0}s
    public static var shellSeconds: String { Strings.get("ShellSeconds") }

    /// Copy
    public static var shellCopy: String { Strings.get("ShellCopy") }

    /// Fold
    public static var shellFold: String { Strings.get("ShellFold") }

    /// Explain
    public static var shellExplain: String { Strings.get("ShellExplain") }

    /// Asking Claude Code…
    public static var shellExplaining: String { Strings.get("ShellExplaining") }

    /// Claude Code did not answer. Press Explain again in a minute.
    public static var shellExplainFailed: String { Strings.get("ShellExplainFailed") }

    /// {0}   **{key:complete}** take
    public static var shellSuggestion: String { InputMap.fill(Strings.get("ShellSuggestion")) }

    /// Claude Code did not answer. Edit the request to ask again.
    public static var shellSuggestFailed: String { Strings.get("ShellSuggestFailed") }

    /// Looking for a command…
    public static var shellSuggesting: String { Strings.get("ShellSuggesting") }

    /// Find in the output
    public static var shellFind: String { Strings.get("ShellFind") }

    /// {0} of {1}
    public static var shellFindCount: String { Strings.get("ShellFindCount") }

    /// Nothing found
    public static var shellFindNone: String { Strings.get("ShellFindNone") }

    /// Yesterday, {0}
    public static var terminalYesterday: String { Strings.get("TerminalYesterday") }

    /// Some agents are still working
    public static var terminalQuitTitle: String { Strings.get("TerminalQuitTitle") }

    /// If you quit Aiko now, Claude Code and the command lines in its window stop.
    public static var terminalQuitBody: String { Strings.get("TerminalQuitBody") }

    /// Stop and quit
    public static var terminalStopAndQuit: String { Strings.get("TerminalStopAndQuit") }

    /// Don’t quit
    public static var terminalDontQuit: String { Strings.get("TerminalDontQuit") }

    /// If you restart Aiko now, Claude Code and the command lines in its window stop.
    public static var terminalRestartBody: String { Strings.get("TerminalRestartBody") }

    /// Stop and restart
    public static var terminalStopAndRestart: String { Strings.get("TerminalStopAndRestart") }

    /// Don’t restart
    public static var terminalDontRestart: String { Strings.get("TerminalDontRestart") }

    /// If you remove Aiko now, Claude Code and the command lines in its window stop.
    public static var terminalRemoveBody: String { Strings.get("TerminalRemoveBody") }

    /// Stop and remove
    public static var terminalStopAndRemove: String { Strings.get("TerminalStopAndRemove") }

    /// Don’t remove
    public static var terminalDontRemove: String { Strings.get("TerminalDontRemove") }

    /// If you remove this environment now, its Claude Code and command lines stop.
    public static var terminalRemoveEnvironmentBody: String { Strings.get("TerminalRemoveEnvironmentBody") }

    /// If you start over now, Claude Code and the command lines in this window stop.
    public static var terminalStartOverBody: String { Strings.get("TerminalStartOverBody") }

    /// Stop and start over
    public static var terminalStopAndStartOver: String { Strings.get("TerminalStopAndStartOver") }

    /// Don’t start over
    public static var terminalDontStartOver: String { Strings.get("TerminalDontStartOver") }

    /// Stop and close
    public static var terminalStopAndClose: String { Strings.get("TerminalStopAndClose") }

    /// Minimize
    public static var terminalMinimize: String { Strings.get("TerminalMinimize") }

    /// Maximize
    public static var terminalMaximize: String { Strings.get("TerminalMaximize") }

    /// Restore
    public static var terminalRestore: String { Strings.get("TerminalRestore") }

    /// {key:editor} editor · {key:dictate} voice · {key:search} search
    public static var terminalKeysClaude: String { InputMap.fill(Strings.get("TerminalKeysClaude")) }

    /// {key:askCommand} ask for a command · {key:findInOutput} find in the output · {key:search}...
    public static var terminalKeysShell: String { InputMap.fill(Strings.get("TerminalKeysShell")) }

    /// 5h
    public static var cardShortSession: String { Strings.get("CardShortSession") }

    /// wk
    public static var cardShortWeek: String { Strings.get("CardShortWeek") }

    /// direct mode on
    public static var terminalDirectOn: String { Strings.get("TerminalDirectOn") }

    /// direct mode off
    public static var terminalDirectOff: String { Strings.get("TerminalDirectOff") }

    /// Close
    public static var terminalCloseWindow: String { Strings.get("TerminalCloseWindow") }

    /// Voice input · {key:dictate}
    public static var voiceButtonTip: String { InputMap.fill(Strings.get("VoiceButtonTip")) }

    /// Finish recording · {key:dictate}
    public static var voiceStopTip: String { InputMap.fill(Strings.get("VoiceStopTip")) }

    /// starting the mic
    public static var voiceWarming: String { Strings.get("VoiceWarming") }

    /// listening {0}
    public static var voiceListening: String { Strings.get("VoiceListening") }

    /// finishing
    public static var voiceFinishing: String { Strings.get("VoiceFinishing") }

    /// on this computer
    public static var voiceOnComputer: String { Strings.get("VoiceOnComputer") }

    /// {key:back} to cancel
    public static var voiceCancelHint: String { InputMap.fill(Strings.get("VoiceCancelHint")) }

    /// No microphone found. Plug one in or allow access to it.
    public static var voiceNoMic: String { Strings.get("VoiceNoMic") }

    /// System Settings
    public static var voiceNoMicLink: String { Strings.get("VoiceNoMicLink") }

    /// macOS does not let Aiko put the number on its Dock icon.
    public static var dockBadgesOffMac: String { Strings.get("DockBadgesOffMac") }

    /// Notification settings
    public static var dockBadgesSettingsMac: String { Strings.get("DockBadgesSettingsMac") }

    /// Claude Code did not open. Press the button again; the log has the details.
    public static var claudeDidNotOpen: String { Strings.get("ClaudeDidNotOpen") }

    /// Aiko could not create the folder {0}. The log has the details.
    public static var folderNotMade: String { Strings.get("FolderNotMade") }

    /// Voice input is off.
    public static var voiceTurnedOff: String { Strings.get("VoiceTurnedOff") }

    /// Voice input needs a speech model, 465MB.
    public static var voiceNeedsModel: String { Strings.get("VoiceNeedsModel") }

    /// Recognition through OpenAI needs your key.
    public static var voiceNeedsKey: String { Strings.get("VoiceNeedsKey") }

    /// Open settings
    public static var voiceOpenSettings: String { Strings.get("VoiceOpenSettings") }

    /// Window
    public static var navTerminal: String { Strings.get("NavTerminal") }

    /// notifications, voice on
    public static var navVoiceOn: String { Strings.get("NavVoiceOn") }

    /// notifications, voice off
    public static var navVoiceOff: String { Strings.get("NavVoiceOff") }

    /// notifications
    public static var notifyLabel: String { Strings.get("NotifyLabel") }

    /// The menu bar icon, the Dock icon and the island show how many agents wait, have finished ...
    public static var notifyWhat: String { Strings.get("NotifyWhat") }

    /// A sound when an agent needs you or stops
    public static var notifySound: String { Strings.get("NotifySound") }

    /// window zoom
    public static var zoomLabel: String { Strings.get("ZoomLabel") }

    /// Text, icons and the terminal change size together. In the terminal window: C⁠m⁠d⁠+⁠= and ...
    public static var zoomWhat: String { Strings.get("ZoomWhat") }

    /// {0}%
    public static var zoomStep: String { Strings.get("ZoomStep") }

    /// Voice input
    public static var voiceToggle: String { Strings.get("VoiceToggle") }

    /// {key:dictate} or the microphone button in the editor.
    public static var voiceToggleWhat: String { InputMap.fill(Strings.get("VoiceToggleWhat")) }

    /// speech language
    public static var voiceLanguageLabel: String { Strings.get("VoiceLanguageLabel") }

    /// Whisper on your computer listens for this language. OpenAI hears the language by itself.
    public static var voiceLanguageWhat: String { Strings.get("VoiceLanguageWhat") }

    /// recognition
    public static var voiceEngineLabel: String { Strings.get("VoiceEngineLabel") }

    /// On this computer
    public static var voiceLocalTitle: String { Strings.get("VoiceLocalTitle") }

    /// Whisper small. Free, and the sound stays on this computer.
    public static var voiceLocalWhat: String { Strings.get("VoiceLocalWhat") }

    /// The speech model, {0}MB, downloads when you turn this on.
    public static var voiceModelWillDownload: String { Strings.get("VoiceModelWillDownload") }

    /// {0} of {1}MB downloaded
    public static var voiceModelDownloaded: String { Strings.get("VoiceModelDownloaded") }

    /// Model downloaded, {0}MB.
    public static var voiceModelReady: String { Strings.get("VoiceModelReady") }

    /// Download stopped at {0} of {1}MB.
    public static var voiceModelStopped: String { Strings.get("VoiceModelStopped") }

    /// The model did not download. Check the connection and try again.
    public static var voiceModelFailed: String { Strings.get("VoiceModelFailed") }

    /// Stop
    public static var voiceDownloadStop: String { Strings.get("VoiceDownloadStop") }

    /// Download
    public static var voiceDownloadGo: String { Strings.get("VoiceDownloadGo") }

    /// Remove the model
    public static var voiceModelRemove: String { Strings.get("VoiceModelRemove") }

    /// OpenAI with your own key
    public static var voiceCloudTitle: String { Strings.get("VoiceCloudTitle") }

    /// gpt-4o-transcribe. Better with terms, billed to your key.
    public static var voiceCloudWhat: String { Strings.get("VoiceCloudWhat") }

    /// This data goes there: the recording of your voice and the names of the folders, branches ...
    public static var voiceHonest: String { Strings.get("VoiceHonest") }

    /// Aiko turns the microphone on only while you dictate. Speech is turned into text locally w...
    public static var voiceMicPurpose: String { Strings.get("VoiceMicPurpose") }

    /// Key
    public static var voiceKeyLabel: String { Strings.get("VoiceKeyLabel") }

    /// Remove key
    public static var voiceKeyRemove: String { Strings.get("VoiceKeyRemove") }

    /// This does not look like an OpenAI key: it starts with sk-.
    public static var voiceKeyBad: String { Strings.get("VoiceKeyBad") }

    /// The Keychain did not save the key.
    public static var voiceKeyNotSaved: String { Strings.get("VoiceKeyNotSaved") }

    /// Kept in the macOS Keychain. Removing Aiko erases it.
    public static var voiceKeyWhere: String { Strings.get("VoiceKeyWhere") }

    /// OpenAI did not take the recording. Check the key and the connection.
    public static var voiceCloudFailed: String { Strings.get("VoiceCloudFailed") }

    /// The OpenAI account is out of money.
    public static var voiceCloudNoMoney: String { Strings.get("VoiceCloudNoMoney") }

    /// OpenAI asks to wait a minute.
    public static var voiceCloudBusy: String { Strings.get("VoiceCloudBusy") }

    /// Office
    public static var office: String { Strings.get("Office") }

    /// Decks
    public static var officeDecks: String { Strings.get("OfficeDecks") }

    /// next up
    public static var officeDecksNext: String { Strings.get("OfficeDecksNext") }

    /// criteria
    public static var officeDecksCriteria: String { Strings.get("OfficeDecksCriteria") }

    /// blockers
    public static var officeDecksBlockers: String { Strings.get("OfficeDecksBlockers") }

    /// No decks yet. Make the first one with N, or ask the agent in a session.
    public static var officeDecksEmpty: String { Strings.get("OfficeDecksEmpty") }

    /// goal
    public static var officeGoal: String { Strings.get("OfficeGoal") }

    /// New deck
    public static var officeNewDeck: String { Strings.get("OfficeNewDeck") }

    /// name
    public static var officeNewDeckName: String { Strings.get("OfficeNewDeckName") }

    /// kind
    public static var officeNewDeckKind: String { Strings.get("OfficeNewDeckKind") }

    /// environment
    public static var officeNewDeckEnvironment: String { Strings.get("OfficeNewDeckEnvironment") }

    /// Product
    public static var officeDeckProduct: String { Strings.get("OfficeDeckProduct") }

    /// Area
    public static var officeDeckArea: String { Strings.get("OfficeDeckArea") }

    /// Releases with versions: Roadmap, criteria, shipping with a tag.
    public static var officeNewDeckProductHint: String { Strings.get("OfficeNewDeckProductHint") }

    /// Goals without versions: Roadmap, criteria, «Reached» instead of shipping.
    public static var officeNewDeckAreaHint: String { Strings.get("OfficeNewDeckAreaHint") }

    /// icon
    public static var officeNewDeckIcon: String { Strings.get("OfficeNewDeckIcon") }

    /// colour
    public static var officeNewDeckColour: String { Strings.get("OfficeNewDeckColour") }

    /// card
    public static var officeShipCardsOne: String { Strings.get("OfficeShipCardsOne") }

    /// cards
    public static var officeShipCardsFew: String { Strings.get("OfficeShipCardsFew") }

    /// cards
    public static var officeShipCardsMany: String { Strings.get("OfficeShipCardsMany") }

    /// day · since {0}
    public static var officeShipDaysOne: String { Strings.get("OfficeShipDaysOne") }

    /// days · since {0}
    public static var officeShipDaysFew: String { Strings.get("OfficeShipDaysFew") }

    /// days · since {0}
    public static var officeShipDaysMany: String { Strings.get("OfficeShipDaysMany") }

    /// criteria
    public static var officeShipCriteria: String { Strings.get("OfficeShipCriteria") }

    /// We did it.
    public static var officeShipCheer: String { Strings.get("OfficeShipCheer") }

    /// What {0} can do now
    public static var officeShipCanNow: String { Strings.get("OfficeShipCanNow") }

    /// What changed: {0}
    public static var officeChanged: String { Strings.get("OfficeChanged") }

    /// the judge said nothing about this item
    public static var judgeLeftOut: String { Strings.get("JudgeLeftOut") }

    /// the judge did not answer
    public static var judgeFailed: String { Strings.get("JudgeFailed") }

    /// proven: {0}
    public static var judgeProven: String { Strings.get("JudgeProven") }

    /// not proven: {0}
    public static var judgeUnproven: String { Strings.get("JudgeUnproven") }

    /// accepted {0} of {1}
    public static var judgeAccepted: String { Strings.get("JudgeAccepted") }

    /// waits for the judge
    public static var judgeWaits: String { Strings.get("JudgeWaits") }

    /// The judge did not accept {0}, and the tries are over. The card waits for you. Not proven:...
    public static var judgeGaveUp: String { Strings.get("JudgeGaveUp") }

    /// The judge of done
    public static var judgeSwitch: String { Strings.get("JudgeSwitch") }

    /// Before an agent's card goes to Done, a cheap model checks every item of its checklist aga...
    public static var judgeSwitchHint: String { Strings.get("JudgeSwitchHint") }

    /// A check costs {0} on average, as Claude Code estimates it; checks so far: {1}.
    public static var judgeCostHint: String { Strings.get("JudgeCostHint") }

    /// now you can: {0}
    public static var officeCriterionNow: String { Strings.get("OfficeCriterionNow") }

    /// Release feed
    public static var officeFeedHead: String { Strings.get("OfficeFeedHead") }

    /// Draft notes copied
    public static var officeNotesCopied: String { Strings.get("OfficeNotesCopied") }

    /// Ship
    public static var officeShipStripCaption: String { Strings.get("OfficeShipStripCaption") }

    /// Hold on: {0} ships.
    public static var officeShipStrip: String { Strings.get("OfficeShipStrip") }

    /// Reach
    public static var officeReachStripCaption: String { Strings.get("OfficeReachStripCaption") }

    /// Hold on: the goal {0} is reached.
    public static var officeReachStrip: String { Strings.get("OfficeReachStrip") }

    /// folder
    public static var officeNewDeckFolder: String { Strings.get("OfficeNewDeckFolder") }

    /// Sessions of the deck start in the Office folder.
    public static var officeNewDeckFolderNone: String { Strings.get("OfficeNewDeckFolderNone") }

    /// Sessions of the deck start here.
    public static var officeNewDeckFolderHint: String { Strings.get("OfficeNewDeckFolderHint") }

    /// Choose
    public static var officeNewDeckFolderPick: String { Strings.get("OfficeNewDeckFolderPick") }

    /// Remove
    public static var officeNewDeckFolderClear: String { Strings.get("OfficeNewDeckFolderClear") }

    /// Create
    public static var create: String { Strings.get("Create") }

    /// Give the deck a name.
    public static var officeNewDeckNoName: String { Strings.get("OfficeNewDeckNoName") }

    /// This name gives no short code for the deck. Use at least two Latin or Russian letters.
    public static var officeNewDeckBadCode: String { Strings.get("OfficeNewDeckBadCode") }

    /// The code {0} is taken by another deck. Change the name a little.
    public static var officeNewDeckCodeTaken: String { Strings.get("OfficeNewDeckCodeTaken") }

    /// Edit the deck
    public static var officeEditDeck: String { Strings.get("OfficeEditDeck") }

    /// Code {0} stays: the numbers of the cards are made with it.
    public static var officeEditDeckCode: String { Strings.get("OfficeEditDeckCode") }

    /// An open blocker holds this criterion. Close the blocker first.
    public static var officeCriterionHeld: String { Strings.get("OfficeCriterionHeld") }

    /// Ship when every criterion is ticked. {0} left: tick them or delete them.
    public static var officeShipRefused: String { Strings.get("OfficeShipRefused") }

    /// The goal is reached when every criterion is ticked. {0} left: tick them or delete them.
    public static var officeReachRefused: String { Strings.get("OfficeReachRefused") }

    /// Ship
    public static var officeReleaseShipTip: String { Strings.get("OfficeReleaseShipTip") }

    /// Goal reached
    public static var officeGoalReachTip: String { Strings.get("OfficeGoalReachTip") }

    /// Whole release for today
    public static var officeReleaseFocusTip: String { Strings.get("OfficeReleaseFocusTip") }

    /// Whole goal for today
    public static var officeGoalFocusTip: String { Strings.get("OfficeGoalFocusTip") }

    /// Start a session for this release
    public static var officeReleaseSessionTip: String { Strings.get("OfficeReleaseSessionTip") }

    /// Start a session for this goal
    public static var officeGoalSessionTip: String { Strings.get("OfficeGoalSessionTip") }

    /// Let's work on “{0}” of the deck {1}. First look at where we stopped: the cards in work, t...
    public static var officeReleaseSessionPrompt: String { Strings.get("OfficeReleaseSessionPrompt") }

    /// Delete the release
    public static var officeReleaseDeleteTip: String { Strings.get("OfficeReleaseDeleteTip") }

    /// Delete the goal
    public static var officeGoalDeleteTip: String { Strings.get("OfficeGoalDeleteTip") }

    /// Delete this release?
    public static var officeReleaseDeleteTitle: String { Strings.get("OfficeReleaseDeleteTitle") }

    /// Delete this goal?
    public static var officeGoalDeleteTitle: String { Strings.get("OfficeGoalDeleteTitle") }

    /// “{0}” goes away. Its cards stay in the deck without a release.
    public static var officeReleaseDeleteBody: String { Strings.get("OfficeReleaseDeleteBody") }

    /// “{0}” goes away. Its cards stay in the deck without a goal.
    public static var officeGoalDeleteBody: String { Strings.get("OfficeGoalDeleteBody") }

    /// release
    public static var officeReleaseWord: String { Strings.get("OfficeReleaseWord") }

    /// New release
    public static var officeNewRelease: String { Strings.get("OfficeNewRelease") }

    /// New goal
    public static var officeNewGoal: String { Strings.get("OfficeNewGoal") }

    /// deck
    public static var officeChipDeck: String { Strings.get("OfficeChipDeck") }

    /// Open the deck
    public static var officeChipDeckTip: String { Strings.get("OfficeChipDeckTip") }

    /// month
    public static var officeChipMonth: String { Strings.get("OfficeChipMonth") }

    /// cards
    public static var officeChipCards: String { Strings.get("OfficeChipCards") }

    /// choose
    public static var officeChipChoose: String { Strings.get("OfficeChipChoose") }

    /// {0} of {1}
    public static var officeOf: String { Strings.get("OfficeOf") }

    /// criteria {0} of {1}
    public static var officeCriteriaCount: String { Strings.get("OfficeCriteriaCount") }

    /// New criterion
    public static var officeCriterionNew: String { Strings.get("OfficeCriterionNew") }

    /// Delete criterion
    public static var officeCriterionDelete: String { Strings.get("OfficeCriterionDelete") }

    /// cards · {0}
    public static var officeReleaseCardsCount: String { Strings.get("OfficeReleaseCardsCount") }

    /// New card in this release
    public static var officeReleaseNewCard: String { Strings.get("OfficeReleaseNewCard") }

    /// New card for this goal
    public static var officeGoalNewCard: String { Strings.get("OfficeGoalNewCard") }

    /// Release name
    public static var officeReleaseName: String { Strings.get("OfficeReleaseName") }

    /// Goal name
    public static var officeGoalName: String { Strings.get("OfficeGoalName") }

    /// Goal: what changes when the release is out
    public static var officeReleaseGoalHint: String { Strings.get("OfficeReleaseGoalHint") }

    /// What changes when the goal is reached
    public static var officeGoalGoalHint: String { Strings.get("OfficeGoalGoalHint") }

    /// shipped
    public static var officeShipped: String { Strings.get("OfficeShipped") }

    /// reached
    public static var officeReached: String { Strings.get("OfficeReached") }

    /// Open “{0}”
    public static var officeOpenRelease: String { Strings.get("OfficeOpenRelease") }

    /// Choose a deck first.
    public static var officeReleaseNoDeck: String { Strings.get("OfficeReleaseNoDeck") }

    /// Unlink from the session
    public static var officeUnlinkTip: String { Strings.get("OfficeUnlinkTip") }

    /// Open the card
    public static var officeOpenCardTip: String { Strings.get("OfficeOpenCardTip") }

    /// Roadmap
    public static var officeRoadmap: String { Strings.get("OfficeRoadmap") }

    /// Today
    public static var officeToday: String { Strings.get("OfficeToday") }

    /// Tomorrow
    public static var officeTomorrow: String { Strings.get("OfficeTomorrow") }

    /// This week
    public static var officeWeek: String { Strings.get("OfficeWeek") }

    /// promise
    public static var officePromise: String { Strings.get("OfficePromise") }

    /// forecast
    public static var officeForecast: String { Strings.get("OfficeForecast") }

    /// intent
    public static var officeIntent: String { Strings.get("OfficeIntent") }

    /// {0} · {1:ddd, MMMM d}
    public static var officeFocusDay: String { Strings.get("OfficeFocusDay") }

    /// {0} · until {1:ddd, MMMM d}
    public static var officeFocusUntil: String { Strings.get("OfficeFocusUntil") }

    /// {0} of {1} done · norm {2}
    public static var officeFocusCount: String { Strings.get("OfficeFocusCount") }

    /// both environments: {0} of {1}
    public static var officeFocusBoth: String { Strings.get("OfficeFocusBoth") }

    /// No release
    public static var officeNoRelease: String { Strings.get("OfficeNoRelease") }

    /// debt
    public static var officeTypeDebt: String { Strings.get("OfficeTypeDebt") }

    /// idea
    public static var officeTypeIdea: String { Strings.get("OfficeTypeIdea") }

    /// blocker
    public static var officeTypeBlocker: String { Strings.get("OfficeTypeBlocker") }

    /// this month · {0:MMMM}
    public static var officeThisMonth: String { Strings.get("OfficeThisMonth") }

    /// next · {0:MMMM}
    public static var officeNextMonth: String { Strings.get("OfficeNextMonth") }

    /// Later
    public static var officeLater: String { Strings.get("OfficeLater") }

    /// Done
    public static var officeDone: String { Strings.get("OfficeDone") }

    /// today
    public static var officeWhenToday: String { Strings.get("OfficeWhenToday") }

    /// tomorrow
    public static var officeWhenTomorrow: String { Strings.get("OfficeWhenTomorrow") }

    /// this week
    public static var officeWhenWeek: String { Strings.get("OfficeWhenWeek") }

    /// later
    public static var officeWhenLater: String { Strings.get("OfficeWhenLater") }

    /// done
    public static var officeWhenDone: String { Strings.get("OfficeWhenDone") }

    /// done today
    public static var officeWhenDoneToday: String { Strings.get("OfficeWhenDoneToday") }

    /// This month
    public static var officeRoadmapThisMonth: String { Strings.get("OfficeRoadmapThisMonth") }

    /// Next month
    public static var officeRoadmapNextMonth: String { Strings.get("OfficeRoadmapNextMonth") }

    /// Later
    public static var officeRoadmapLater: String { Strings.get("OfficeRoadmapLater") }

    /// {0} · {1:MMMM}
    public static var officeRoadmapWhen: String { Strings.get("OfficeRoadmapWhen") }

    /// all decks
    public static var officeAllDecks: String { Strings.get("OfficeAllDecks") }

    /// Show one deck
    public static var officeFilterTip: String { Strings.get("OfficeFilterTip") }

    /// moved from {0}
    public static var officeMovedFrom: String { Strings.get("OfficeMovedFrom") }

    /// from {0} to {1}, {2:MMMM d}
    public static var officeMove: String { Strings.get("OfficeMove") }

    /// from {0} to later, {1:MMMM d}
    public static var officeMoveLater: String { Strings.get("OfficeMoveLater") }

    /// Archive
    public static var archiveTitle: String { Strings.get("ArchiveTitle") }

    /// card
    public static var archiveColumnCard: String { Strings.get("ArchiveColumnCard") }

    /// deck
    public static var archiveColumnDeck: String { Strings.get("ArchiveColumnDeck") }

    /// archived
    public static var archiveColumnWhen: String { Strings.get("ArchiveColumnWhen") }

    /// Search the archive
    public static var archiveSearch: String { Strings.get("ArchiveSearch") }

    /// {0} of {1} found
    public static var archiveFound: String { Strings.get("ArchiveFound") }

    /// No archived cards match “{0}”.
    public static var archiveNothing: String { Strings.get("ArchiveNothing") }

    /// The archive is empty. Cards come here when you clear them after the weekly review.
    public static var archiveEmpty: String { Strings.get("ArchiveEmpty") }

    /// Return to the deck's Done
    public static var archiveRestoreTip: String { Strings.get("ArchiveRestoreTip") }

    /// Delete forever
    public static var archiveDeleteTip: String { Strings.get("ArchiveDeleteTip") }

    /// Delete this card forever?
    public static var archiveDeleteTitle: String { Strings.get("ArchiveDeleteTitle") }

    /// “{0}” from the {1} deck leaves the archive. You can't get it back.
    public static var archiveDeleteBody: String { Strings.get("ArchiveDeleteBody") }

    /// “{0}” leaves the archive. You can't get it back.
    public static var archiveDeleteBodyNoDeck: String { Strings.get("ArchiveDeleteBodyNoDeck") }

    /// The Office folder of this environment. Aiko made it, and it can't be removed.
    public static var officeSettingsPinnedTip: String { Strings.get("OfficeSettingsPinnedTip") }

    /// office
    public static var officeSettingsSection: String { Strings.get("OfficeSettingsSection") }

    /// Office in this environment
    public static var officeSettingsSwitch: String { Strings.get("OfficeSettingsSwitch") }

    /// Turn it off and the Office of this environment leaves the window and the sessions. The de...
    public static var officeSettingsSwitchHint: String { Strings.get("OfficeSettingsSwitchHint") }

    /// Daily norm
    public static var officeSettingsNorm: String { Strings.get("OfficeSettingsNorm") }

    /// How many cards you take a day in this environment.
    public static var officeSettingsNormHint: String { Strings.get("OfficeSettingsNormHint") }

    /// Both together: {0}.
    public static var officeSettingsNormBoth: String { Strings.get("OfficeSettingsNormBoth") }

    /// Copies
    public static var officeSettingsCopies: String { Strings.get("OfficeSettingsCopies") }

    /// Once a day, kept for 30 days. The Office folder holds the Office file, the archive and th...
    public static var officeSettingsCopiesHint: String { Strings.get("OfficeSettingsCopiesHint") }

    /// No copies yet: the first one is made today.
    public static var officeSettingsNoCopies: String { Strings.get("OfficeSettingsNoCopies") }

    /// {0} more
    public static var officeSettingsMore: String { Strings.get("OfficeSettingsMore") }

    /// Restore from copy
    public static var officeSettingsRestore: String { Strings.get("OfficeSettingsRestore") }

    /// Saves a copy of the current file first
    public static var officeSettingsRestoreTip: String { Strings.get("OfficeSettingsRestoreTip") }

    /// The Office is back as it was in the copy of {0}.
    public static var officeSettingsRestored: String { Strings.get("OfficeSettingsRestored") }

    /// Archive: archive.json · {0}
    public static var officeSettingsArchive: String { Strings.get("OfficeSettingsArchive") }

    /// {0} card
    public static var officeCardsOne: String { Strings.get("OfficeCardsOne") }

    /// {0} cards
    public static var officeCardsFew: String { Strings.get("OfficeCardsFew") }

    /// {0} cards
    public static var officeCardsMany: String { Strings.get("OfficeCardsMany") }

    /// No goal
    public static var officeNoGoal: String { Strings.get("OfficeNoGoal") }

    /// New card
    public static var officeNewCard: String { Strings.get("OfficeNewCard") }

    /// task
    public static var officeTypeTask: String { Strings.get("OfficeTypeTask") }

    /// waits for a blocker
    public static var officeBlockedMark: String { Strings.get("OfficeBlockedMark") }

    /// Done needs the whole checklist closed. {0} left: tick them or delete them.
    public static var officeDoneRefused: String { Strings.get("OfficeDoneRefused") }

    /// The Office files are busy right now. Nothing changed, try again.
    public static var officeBusy: String { Strings.get("OfficeBusy") }

    /// This is not in the Office any more. An agent may have moved or deleted it.
    public static var officeGone: String { Strings.get("OfficeGone") }

    /// The release is shipped and can no longer change.
    public static var officeShippedNoChange: String { Strings.get("OfficeShippedNoChange") }

    /// The goal is reached and can no longer change.
    public static var officeReachedNoChange: String { Strings.get("OfficeReachedNoChange") }

    /// Aiko could not read the Office files just now. Close what holds them and open the Office ...
    public static var officeUnread: String { Strings.get("OfficeUnread") }

    /// Aiko wrote {0} but could not write {1}. Moved cards may be in both files now: look at the...
    public static var officePartlyWritten: String { Strings.get("OfficePartlyWritten") }

    /// {0} of this Office is spoiled, and Aiko cannot read it. The file stays as it is and nothi...
    public static var officeSpoiled: String { Strings.get("OfficeSpoiled") }

    /// For today
    public static var officeMenuToday: String { Strings.get("OfficeMenuToday") }

    /// For tomorrow
    public static var officeMenuTomorrow: String { Strings.get("OfficeMenuTomorrow") }

    /// No date
    public static var officeMenuUnfocus: String { Strings.get("OfficeMenuUnfocus") }

    /// Open
    public static var officeMenuOpen: String { Strings.get("OfficeMenuOpen") }

    /// status
    public static var officeChipStatus: String { Strings.get("OfficeChipStatus") }

    /// type
    public static var officeChipType: String { Strings.get("OfficeChipType") }

    /// release
    public static var officeChipRelease: String { Strings.get("OfficeChipRelease") }

    /// when
    public static var officeChipFocus: String { Strings.get("OfficeChipFocus") }

    /// none
    public static var officeChipNoDate: String { Strings.get("OfficeChipNoDate") }

    /// repeat
    public static var officeChipRepeat: String { Strings.get("OfficeChipRepeat") }

    /// no release
    public static var officeChipNoRelease: String { Strings.get("OfficeChipNoRelease") }

    /// no goal
    public static var officeChipNoGoal: String { Strings.get("OfficeChipNoGoal") }

    /// no
    public static var officeRepeatNone: String { Strings.get("OfficeRepeatNone") }

    /// every day
    public static var officeRepeatDaily: String { Strings.get("OfficeRepeatDaily") }

    /// once a week
    public static var officeRepeatWeekly: String { Strings.get("OfficeRepeatWeekly") }

    /// skip this time
    public static var officeRepeatSkip: String { Strings.get("OfficeRepeatSkip") }

    /// again on {0}
    public static var officeRepeatAgainDay: String { Strings.get("OfficeRepeatAgainDay") }

    /// again in the week of {0} – {1}
    public static var officeRepeatAgainWeek: String { Strings.get("OfficeRepeatAgainWeek") }

    /// checklist {0} of {1}
    public static var officeChecklistCount: String { Strings.get("OfficeChecklistCount") }

    /// New item
    public static var officeChecklistNew: String { Strings.get("OfficeChecklistNew") }

    /// Delete item
    public static var officeChecklistDelete: String { Strings.get("OfficeChecklistDelete") }

    /// comments · {0}
    public static var officeComments: String { Strings.get("OfficeComments") }

    /// Comment
    public static var officeCommentField: String { Strings.get("OfficeCommentField") }

    /// Send
    public static var officeCommentSend: String { Strings.get("OfficeCommentSend") }

    /// agent
    public static var officeCommentAgent: String { Strings.get("OfficeCommentAgent") }

    /// you
    public static var officeCommentOwner: String { Strings.get("OfficeCommentOwner") }

    /// yesterday, {0}
    public static var officeYesterday: String { Strings.get("OfficeYesterday") }

    /// Done
    public static var officeCardDoneTip: String { Strings.get("OfficeCardDoneTip") }

    /// Back to Today
    public static var officeCardUndoneTip: String { Strings.get("OfficeCardUndoneTip") }

    /// For today
    public static var officeCardFocusTip: String { Strings.get("OfficeCardFocusTip") }

    /// Start a session for this card
    public static var officeCardSessionTip: String { Strings.get("OfficeCardSessionTip") }

    /// Archive
    public static var officeCardArchiveTip: String { Strings.get("OfficeCardArchiveTip") }

    /// Delete
    public static var officeDelete: String { Strings.get("OfficeDelete") }

    /// Delete this card?
    public static var officeCardDeleteTitle: String { Strings.get("OfficeCardDeleteTitle") }

    /// “{0}” from the {1} deck goes away. You can't get it back.
    public static var officeCardDeleteBody: String { Strings.get("OfficeCardDeleteBody") }

    /// “{0}” goes away. You can't get it back.
    public static var officeCardDeleteBodyInbox: String { Strings.get("OfficeCardDeleteBodyInbox") }

    /// Inbox
    public static var officeInbox: String { Strings.get("OfficeInbox") }

    /// Description
    public static var officeCardDescription: String { Strings.get("OfficeCardDescription") }

    /// today, {0}
    public static var officeTodayAt: String { Strings.get("OfficeTodayAt") }

    /// Plan
    public static var officePlan: String { Strings.get("OfficePlan") }

    /// Dashboard
    public static var officeDashboard: String { Strings.get("OfficeDashboard") }

    /// Search · {key:search}
    public static var officeSearchTip: String { InputMap.fill(Strings.get("OfficeSearchTip")) }

    /// search
    public static var keysSearch: String { Strings.get("KeysSearch") }

    /// cancel
    public static var keysCancel: String { Strings.get("KeysCancel") }

    /// delete
    public static var keysDelete: String { Strings.get("KeysDelete") }

    /// delete forever
    public static var keysDeleteForever: String { Strings.get("KeysDeleteForever") }

    /// close
    public static var keysClose: String { Strings.get("KeysClose") }

    /// {0} {1}s
    public static var keysHold: String { Strings.get("KeysHold") }

    /// {0} · {1} more
    public static var keysMore: String { Strings.get("KeysMore") }

    /// Delete forever
    public static var holdStripCaption: String { Strings.get("HoldStripCaption") }

    /// free
    public static var signYourTurn: String { Strings.get("SignYourTurn") }

    /// asks you
    public static var signAsksYou: String { Strings.get("SignAsksYou") }

    /// not accepted by the judge
    public static var signNotAccepted: String { Strings.get("SignNotAccepted") }

    /// blocked
    public static var signBlocked: String { Strings.get("SignBlocked") }

    /// open
    public static var signOpen: String { Strings.get("SignOpen") }

    /// done
    public static var signDone: String { Strings.get("SignDone") }

    /// Taken for the week
    public static var planTakenForWeek: String { Strings.get("PlanTakenForWeek") }

    /// both environments
    public static var planBothEnvironments: String { Strings.get("PlanBothEnvironments") }

    /// Releases and goals
    public static var planReleasesAndGoals: String { Strings.get("PlanReleasesAndGoals") }

    /// {0} and later
    public static var planMonthAndOn: String { Strings.get("PlanMonthAndOn") }

    /// day
    public static var planScaleDay: String { Strings.get("PlanScaleDay") }

    /// month
    public static var planScaleMonth: String { Strings.get("PlanScaleMonth") }

    /// {0} · now
    public static var planMonthNow: String { Strings.get("PlanMonthNow") }

    /// This month · {0}
    public static var planMonthThis: String { Strings.get("PlanMonthThis") }

    /// Next · {0}
    public static var planMonthNext: String { Strings.get("PlanMonthNext") }

    /// {0} of {1}
    public static var planCountOf: String { Strings.get("PlanCountOf") }

    /// Nothing for today in this deck. Drag a card here, or pick one and press {key:step}.
    public static var deckEmptyToday: String { InputMap.fill(Strings.get("DeckEmptyToday")) }

    /// Nothing for tomorrow. Drag a card here.
    public static var officeEmptyTomorrow: String { Strings.get("OfficeEmptyTomorrow") }

    /// Nothing for this week. Drag a card here from Later.
    public static var deckEmptyWeek: String { Strings.get("DeckEmptyWeek") }

    /// The queue is empty. {key:new} makes a new card.
    public static var deckEmptyLater: String { InputMap.fill(Strings.get("DeckEmptyLater")) }

    /// No cards in this deck yet. {key:new} makes one, or ask the agent in a session to lay out ...
    public static var deckEmptyDeck: String { InputMap.fill(Strings.get("DeckEmptyDeck")) }

    /// No closed cards yet. A card comes here with {key:done} once its checklist is closed.
    public static var deckEmptyDone: String { InputMap.fill(Strings.get("DeckEmptyDone")) }

    /// Nothing for today. Drag a card from Tomorrow or This week, or open a deck: its queue is i...
    public static var planEmptyToday: String { Strings.get("PlanEmptyToday") }

    /// Cards come from decks. Make your first deck in the column on the left.
    public static var planNoDecks: String { Strings.get("PlanNoDecks") }

    /// No decks yet. A deck is a project or an area of life with its own folder.
    public static var deckColumnEmpty: String { Strings.get("DeckColumnEmpty") }

    /// Here you'll see what you and your agents closed this week: a division per card, in the co...
    public static var dashEmptyWeekBoard: String { Strings.get("DashEmptyWeekBoard") }

    /// Here you'll see the releases you ship, month by month, in the colour of their deck. Ship ...
    public static var dashEmptyQuarterBoard: String { Strings.get("DashEmptyQuarterBoard") }

    /// Nothing for this week. Drag a card here, or take one from Later in its deck.
    public static var planEmptyWeek: String { Strings.get("PlanEmptyWeek") }

    /// The week starts clean. What was not done last week went first into Later of its deck: {0}.
    public static var planWeekCarried: String { Strings.get("PlanWeekCarried") }

    /// No releases this month. Drag one here from Next or Later.
    public static var planEmptyThisMonth: String { Strings.get("PlanEmptyThisMonth") }

    /// Nothing for next month. Drag a release here.
    public static var planEmptyNextMonth: String { Strings.get("PlanEmptyNextMonth") }

    /// No plans further out. {key:newRelease} makes a new release.
    public static var planEmptyLaterMonths: String { InputMap.fill(Strings.get("PlanEmptyLaterMonths")) }

    /// goal · {0}
    public static var planGoalMeta: String { Strings.get("PlanGoalMeta") }

    /// Done
    public static var planDone: String { Strings.get("PlanDone") }

    /// Other
    public static var planOther: String { Strings.get("PlanOther") }

    /// Criteria
    public static var planCriteria: String { Strings.get("PlanCriteria") }

    /// Cards
    public static var planCards: String { Strings.get("PlanCards") }

    /// {0} · week
    public static var planDeckWeek: String { Strings.get("PlanDeckWeek") }

    /// {0} · by month
    public static var planDeckMonths: String { Strings.get("PlanDeckMonths") }

    /// scale
    public static var planKeyScale: String { Strings.get("PlanKeyScale") }

    /// open
    public static var planKeyOpen: String { Strings.get("PlanKeyOpen") }

    /// clear
    public static var planKeyClear: String { Strings.get("PlanKeyClear") }

    /// close settings
    public static var settingsKeysClose: String { Strings.get("SettingsKeysClose") }

    /// check for updates
    public static var settingsKeyCheckUpdates: String { Strings.get("SettingsKeyCheckUpdates") }

    /// install {0}
    public static var settingsKeyInstall: String { Strings.get("SettingsKeyInstall") }

    /// restart Aiko
    public static var settingsKeyRestartAiko: String { Strings.get("SettingsKeyRestartAiko") }

    /// open download page
    public static var settingsKeyDownloadPage: String { Strings.get("SettingsKeyDownloadPage") }

    /// check access
    public static var settingsKeyCheckAccess: String { Strings.get("SettingsKeyCheckAccess") }

    /// set it up
    public static var settingsKeySetUpAccess: String { Strings.get("SettingsKeySetUpAccess") }

    /// copy
    public static var settingsKeyCopy: String { Strings.get("SettingsKeyCopy") }

    /// start over
    public static var settingsKeyStartOver: String { Strings.get("SettingsKeyStartOver") }

    /// remove Aiko
    public static var settingsKeyRemoveAiko: String { Strings.get("SettingsKeyRemoveAiko") }

    /// quit Aiko
    public static var settingsKeyQuit: String { Strings.get("SettingsKeyQuit") }

    /// sign in
    public static var settingsKeySignIn: String { Strings.get("SettingsKeySignIn") }

    /// sign in again
    public static var settingsKeySignInAgain: String { Strings.get("SettingsKeySignInAgain") }

    /// add
    public static var settingsKeyAddFolder: String { Strings.get("SettingsKeyAddFolder") }

    /// unbind
    public static var settingsKeyUnbind: String { Strings.get("SettingsKeyUnbind") }

    /// remove binding
    public static var settingsKeyRemoveBinding: String { Strings.get("SettingsKeyRemoveBinding") }

    /// set up environments
    public static var settingsKeySetUpCommands: String { Strings.get("SettingsKeySetUpCommands") }

    /// rename to {0}
    public static var settingsKeyRename: String { Strings.get("SettingsKeyRename") }

    /// restore from copy
    public static var settingsKeyRestore: String { Strings.get("SettingsKeyRestore") }

    /// remove environment
    public static var settingsKeyRemoveEnvironment: String { Strings.get("SettingsKeyRemoveEnvironment") }

    /// download
    public static var settingsKeyDownloadModel: String { Strings.get("SettingsKeyDownloadModel") }

    /// stop
    public static var settingsKeyStopModel: String { Strings.get("SettingsKeyStopModel") }

    /// remove model
    public static var settingsKeyRemoveModel: String { Strings.get("SettingsKeyRemoveModel") }

    /// save key
    public static var settingsKeySaveKey: String { Strings.get("SettingsKeySaveKey") }

    /// remove key
    public static var settingsKeyRemoveKey: String { Strings.get("SettingsKeyRemoveKey") }

    /// add a fact
    public static var settingsKeyAddFact: String { Strings.get("SettingsKeyAddFact") }

    /// open file
    public static var settingsKeyOpenFile: String { Strings.get("SettingsKeyOpenFile") }

    /// erase
    public static var settingsKeyErase: String { Strings.get("SettingsKeyErase") }

    /// erase memory
    public static var settingsKeyEraseMemory: String { Strings.get("SettingsKeyEraseMemory") }

    /// reset ID
    public static var settingsKeyResetId: String { Strings.get("SettingsKeyResetId") }

    /// open PRIVACY.md
    public static var settingsKeyOpenPrivacy: String { Strings.get("SettingsKeyOpenPrivacy") }

    /// {0} no longer opens in {1}: Claude Code there starts in the environment that takes every ...
    public static var settingsUnbindAsk: String { Strings.get("SettingsUnbindAsk") }

    /// The model leaves this computer, {0}MB. To dictate on the computer, it has to download again.
    public static var settingsModelAsk: String { Strings.get("SettingsModelAsk") }

    /// The key leaves the Windows Credential Manager. To recognise through OpenAI, you will ente...
    public static var settingsKeyAsk: String { Strings.get("SettingsKeyAsk") }

    /// character · temperament
    public static var sectionCharacter: String { Strings.get("SectionCharacter") }

    /// what she remembers about you · {0} of {1}
    public static var sectionRemembers: String { Strings.get("SectionRemembers") }

    /// what she can do · skills · {0}
    public static var sectionCanDo: String { Strings.get("SectionCanDo") }

    /// voice
    public static var voiceLabel: String { Strings.get("VoiceLabel") }

    /// to session
    public static var keysSession: String { Strings.get("KeysSession") }

    /// to session · running
    public static var keysToSession: String { Strings.get("KeysToSession") }

    /// item
    public static var keysItem: String { Strings.get("KeysItem") }

    /// card
    public static var keysCard: String { Strings.get("KeysCard") }

    /// edit
    public static var keysEdit: String { Strings.get("KeysEdit") }

    /// done
    public static var keysDone: String { Strings.get("KeysDone") }

    /// {0} · not proven {1}, open {2}
    public static var keysDoneUnproven: String { Strings.get("KeysDoneUnproven") }

    /// not done
    public static var keysUndone: String { Strings.get("KeysUndone") }

    /// criterion
    public static var keysCriterion: String { Strings.get("KeysCriterion") }

    /// release
    public static var keysRelease: String { Strings.get("KeysRelease") }

    /// goal
    public static var keysGoal: String { Strings.get("KeysGoal") }

    /// ship
    public static var keysShip: String { Strings.get("KeysShip") }

    /// reached
    public static var keysReach: String { Strings.get("KeysReach") }

    /// deck
    public static var keysDeck: String { Strings.get("KeysDeck") }

    /// draft notes
    public static var keysNotes: String { Strings.get("KeysNotes") }

    /// card
    public static var officeWindowCard: String { Strings.get("OfficeWindowCard") }

    /// Deck
    public static var officePropDeck: String { Strings.get("OfficePropDeck") }

    /// Release
    public static var officePropRelease: String { Strings.get("OfficePropRelease") }

    /// Wave
    public static var officePropWave: String { Strings.get("OfficePropWave") }

    /// Waves
    public static var officePropWaves: String { Strings.get("OfficePropWaves") }

    /// {0} of {1} live
    public static var officeWavesLive: String { Strings.get("OfficeWavesLive") }

    /// live
    public static var officeWaveLive: String { Strings.get("OfficeWaveLive") }

    /// No wave
    public static var officeNoWave: String { Strings.get("OfficeNoWave") }

    /// Goal
    public static var officePropGoal: String { Strings.get("OfficePropGoal") }

    /// When
    public static var officePropWhen: String { Strings.get("OfficePropWhen") }

    /// Session
    public static var officePropSession: String { Strings.get("OfficePropSession") }

    /// Month
    public static var officePropMonth: String { Strings.get("OfficePropMonth") }

    /// Cards
    public static var officePropCards: String { Strings.get("OfficePropCards") }

    /// Repeat
    public static var officePropRepeat: String { Strings.get("OfficePropRepeat") }

    /// none
    public static var officeNoSession: String { Strings.get("OfficeNoSession") }

    /// Checklist
    public static var officeChecklistHead: String { Strings.get("OfficeChecklistHead") }

    /// Criteria
    public static var officeCriteriaHead: String { Strings.get("OfficeCriteriaHead") }

    /// {0} of {1} ticked
    public static var officeTickedOf: String { Strings.get("OfficeTickedOf") }

    /// Comments
    public static var officeCommentsHead: String { Strings.get("OfficeCommentsHead") }

    /// No comments yet. C to write the first.
    public static var officeNoComments: String { Strings.get("OfficeNoComments") }

    /// Done at {0}
    public static var officeDoneAt: String { Strings.get("OfficeDoneAt") }

    /// Done on {0}
    public static var officeDoneOn: String { Strings.get("OfficeDoneOn") }

    /// Shipped on {0}
    public static var officeShippedOn: String { Strings.get("OfficeShippedOn") }

    /// Reached on {0}
    public static var officeReachedOn: String { Strings.get("OfficeReachedOn") }

    /// “{0}”
    public static var officeQuoted: String { Strings.get("OfficeQuoted") }

    /// Card {0} can't be brought back.
    public static var officeCardDeleteStrip: String { Strings.get("OfficeCardDeleteStrip") }

    /// Release {0} and its {1} can't be brought back.
    public static var officeReleaseDeleteStrip: String { Strings.get("OfficeReleaseDeleteStrip") }

    /// Release {0} can't be brought back.
    public static var officeReleaseDeleteStripBare: String { Strings.get("OfficeReleaseDeleteStripBare") }

    /// Goal {0} and its {1} can't be brought back.
    public static var officeGoalDeleteStrip: String { Strings.get("OfficeGoalDeleteStrip") }

    /// Goal {0} can't be brought back.
    public static var officeGoalDeleteStripBare: String { Strings.get("OfficeGoalDeleteStripBare") }

    /// {0} criterion
    public static var officeCriteriaOne: String { Strings.get("OfficeCriteriaOne") }

    /// {0} criteria
    public static var officeCriteriaFew: String { Strings.get("OfficeCriteriaFew") }

    /// {0} criteria
    public static var officeCriteriaMany: String { Strings.get("OfficeCriteriaMany") }

    /// {0} card stays in the deck without {1}.
    public static var officeStayOne: String { Strings.get("OfficeStayOne") }

    /// {0} cards stay in the deck without {1}.
    public static var officeStayFew: String { Strings.get("OfficeStayFew") }

    /// {0} cards stay in the deck without {1}.
    public static var officeStayMany: String { Strings.get("OfficeStayMany") }

    /// a release
    public static var officeWithoutRelease: String { Strings.get("OfficeWithoutRelease") }

    /// a goal
    public static var officeWithoutGoal: String { Strings.get("OfficeWithoutGoal") }

    /// archive
    public static var keysArchive: String { Strings.get("KeysArchive") }

    /// Type
    public static var officePropType: String { Strings.get("OfficePropType") }

    /// all for today
    public static var officeAllToday: String { Strings.get("OfficeAllToday") }

    /// collapse
    public static var keysFold: String { Strings.get("KeysFold") }

    /// expand
    public static var keysUnfold: String { Strings.get("KeysUnfold") }

    /// new
    public static var keysNew: String { Strings.get("KeysNew") }

    /// new deck
    public static var keysNewDeck: String { Strings.get("KeysNewDeck") }

    /// step
    public static var keysChecklistStep: String { Strings.get("KeysChecklistStep") }

    /// move
    public static var keysStep: String { Strings.get("KeysStep") }

    /// save
    public static var keysSave: String { Strings.get("KeysSave") }

    /// keep
    public static var keysKeep: String { Strings.get("KeysKeep") }

    /// dictate
    public static var keysDictate: String { Strings.get("KeysDictate") }

    /// editor
    public static var keysEditor: String { Strings.get("KeysEditor") }

    /// ask for a command
    public static var keysAskCommand: String { Strings.get("KeysAskCommand") }

    /// find in the output
    public static var keysFindInOutput: String { Strings.get("KeysFindInOutput") }

    /// {0}h
    public static var spanHours: String { Strings.get("SpanHours") }

    /// {0}d
    public static var spanDays: String { Strings.get("SpanDays") }

    /// until {0}
    public static var limitUntil: String { Strings.get("LimitUntil") }

    /// Mon
    public static var dayMonShort: String { Strings.get("DayMonShort") }

    /// Tue
    public static var dayTueShort: String { Strings.get("DayTueShort") }

    /// Wed
    public static var dayWedShort: String { Strings.get("DayWedShort") }

    /// Thu
    public static var dayThuShort: String { Strings.get("DayThuShort") }

    /// Fri
    public static var dayFriShort: String { Strings.get("DayFriShort") }

    /// Sat
    public static var daySatShort: String { Strings.get("DaySatShort") }

    /// Sun
    public static var daySunShort: String { Strings.get("DaySunShort") }

    /// close?
    public static var terminalCloseAsk: String { Strings.get("TerminalCloseAsk") }

    /// stop and close?
    public static var terminalStopAndCloseAsk: String { Strings.get("TerminalStopAndCloseAsk") }

    /// No agents running in {0}
    public static var terminalEmptyTitle: String { Strings.get("TerminalEmptyTitle") }

    /// New agent: {key:toSession}, or point at a folder and press "+". Closed ones are in the se...
    public static var terminalEmptyBody: String { InputMap.fill(Strings.get("TerminalEmptyBody")) }

    /// 7 days
    public static var dashScaleWeek: String { Strings.get("DashScaleWeek") }

    /// 90 days
    public static var dashScaleQuarter: String { Strings.get("DashScaleQuarter") }

    /// Done in 7 days
    public static var dashDoneWeek: String { Strings.get("DashDoneWeek") }

    /// Shipped in 90 days
    public static var dashShippedQuarter: String { Strings.get("DashShippedQuarter") }

    /// {0} release
    public static var dashReleasesOne: String { Strings.get("DashReleasesOne") }

    /// {0} releases
    public static var dashReleasesFew: String { Strings.get("DashReleasesFew") }

    /// {0} releases
    public static var dashReleasesMany: String { Strings.get("DashReleasesMany") }

    /// {0} release
    public static var dashShippedOne: String { Strings.get("DashShippedOne") }

    /// {0} releases
    public static var dashShippedFew: String { Strings.get("DashShippedFew") }

    /// {0} releases
    public static var dashShippedMany: String { Strings.get("DashShippedMany") }

    /// ddd d
    public static var dashDayFormat: String { Strings.get("DashDayFormat") }

    /// MMMM d
    public static var dashLongDateFormat: String { Strings.get("DashLongDateFormat") }

    /// Nothing was closed in this window.
    public static var dashEmptyWindow: String { Strings.get("DashEmptyWindow") }

    /// {0}h
    public static var dashAgeHours: String { Strings.get("DashAgeHours") }

    /// {0}d
    public static var dashAgeDays: String { Strings.get("DashAgeDays") }

    /// {0}, {1} · closed {2}
    public static var dashDayClosed: String { Strings.get("DashDayClosed") }

    /// No cards were closed on this day.
    public static var dashEmptyDay: String { Strings.get("DashEmptyDay") }

    /// Nothing was shipped this month.
    public static var dashEmptyMonth: String { Strings.get("DashEmptyMonth") }

    /// {0} in 7 days
    public static var dashDeckWeek: String { Strings.get("DashDeckWeek") }

    /// {0} in 90 days
    public static var dashDeckQuarter: String { Strings.get("DashDeckQuarter") }

    /// back
    public static var dashKeyBack: String { Strings.get("DashKeyBack") }

    /// forward
    public static var dashKeyForward: String { Strings.get("DashKeyForward") }

    /// Deck
    public static var decksColumnDeck: String { Strings.get("DecksColumnDeck") }

    /// today
    public static var decksColumnToday: String { Strings.get("DecksColumnToday") }

    /// tmrw
    public static var decksColumnTomorrow: String { Strings.get("DecksColumnTomorrow") }

    /// week
    public static var decksColumnWeek: String { Strings.get("DecksColumnWeek") }

    /// later
    public static var decksColumnLater: String { Strings.get("DecksColumnLater") }

    /// done
    public static var decksColumnDone: String { Strings.get("DecksColumnDone") }

    /// now
    public static var decksColumnNow: String { Strings.get("DecksColumnNow") }

    /// Shipped
    public static var decksShipped: String { Strings.get("DecksShipped") }

    /// area
    public static var decksArea: String { Strings.get("DecksArea") }

    /// product
    public static var decksProduct: String { Strings.get("DecksProduct") }

    /// Releases · {0}
    public static var decksReleasesCount: String { Strings.get("DecksReleasesCount") }

    /// Goals · {0}
    public static var decksGoalsCount: String { Strings.get("DecksGoalsCount") }

    /// No releases.
    public static var decksNoReleases: String { Strings.get("DecksNoReleases") }

    /// No goals.
    public static var decksNoGoals: String { Strings.get("DecksNoGoals") }

    /// Releases shipped: {0}.
    public static var decksShippedCount: String { Strings.get("DecksShippedCount") }

    /// Goals reached: {0}.
    public static var decksReachedCount: String { Strings.get("DecksReachedCount") }

    /// open deck
    public static var decksKeyOpenDeck: String { Strings.get("DecksKeyOpenDeck") }

    /// new deck
    public static var decksKeyNewDeck: String { Strings.get("DecksKeyNewDeck") }

    /// later
    public static var deckLater: String { Strings.get("DeckLater") }

    /// new card
    public static var deckKeyNewCard: String { Strings.get("DeckKeyNewCard") }

    /// edit
    public static var deckKeyEdit: String { Strings.get("DeckKeyEdit") }

    /// to session
    public static var deckKeySession: String { Strings.get("DeckKeySession") }

    /// to decks
    public static var deckKeyBack: String { Strings.get("DeckKeyBack") }

    /// {0} found
    public static var searchFound: String { Strings.get("SearchFound") }

    /// Found {0}
    public static var searchFoundTitle: String { Strings.get("SearchFoundTitle") }

    /// {0} recent and archived
    public static var searchRecent: String { Strings.get("SearchRecent") }

    /// all
    public static var searchFilterAll: String { Strings.get("SearchFilterAll") }

    /// Conversations
    public static var searchConversations: String { Strings.get("SearchConversations") }

    /// Releases
    public static var searchReleases: String { Strings.get("SearchReleases") }

    /// Cards
    public static var searchCards: String { Strings.get("SearchCards") }

    /// Archive
    public static var searchArchive: String { Strings.get("SearchArchive") }

    /// Nothing found in the conversations, releases and cards of both environments or in the arc...
    public static var searchNothing: String { Strings.get("SearchNothing") }

    /// Nothing found in the conversations, releases, cards or the archive.
    public static var searchNothingOne: String { Strings.get("SearchNothingOne") }

    /// and {0} more
    public static var searchMore: String { Strings.get("SearchMore") }

    /// {0} · archive
    public static var searchArchivedHead: String { Strings.get("SearchArchivedHead") }

    /// Archived
    public static var searchRemoved: String { Strings.get("SearchRemoved") }

    /// Comments
    public static var searchComments: String { Strings.get("SearchComments") }

    /// Checklist · {0} of {1}
    public static var searchChecklist: String { Strings.get("SearchChecklist") }

    /// Last comment · {0}
    public static var searchLastComment: String { Strings.get("SearchLastComment") }

    /// later
    public static var searchLater: String { Strings.get("SearchLater") }

    /// {0} · {1} · conversation
    public static var searchConversationHead: String { Strings.get("SearchConversationHead") }

    /// Last
    public static var searchLast: String { Strings.get("SearchLast") }

    /// State
    public static var searchState: String { Strings.get("SearchState") }

    /// From
    public static var searchStarted: String { Strings.get("SearchStarted") }

    /// First message
    public static var searchFirstMessage: String { Strings.get("SearchFirstMessage") }

    /// {key:open} opens the conversation in its environment and goes on with it.
    public static var searchContinue: String { InputMap.fill(Strings.get("SearchContinue")) }

    /// Back in “{0}” of {1}, where it was before the archive, at {2}.
    public static var searchReturned: String { Strings.get("SearchReturned") }

    /// Back in “{0}”, where it was before the archive, at {1}.
    public static var searchReturnedNoDeck: String { Strings.get("SearchReturnedNoDeck") }

    /// The card {0} and its {1} can't come back.
    public static var searchDelete: String { Strings.get("SearchDelete") }

    /// The card {0} can't come back.
    public static var searchDeleteBare: String { Strings.get("SearchDeleteBare") }

    /// {0} comment
    public static var searchCommentsOne: String { Strings.get("SearchCommentsOne") }

    /// {0} comments
    public static var searchCommentsFew: String { Strings.get("SearchCommentsFew") }

    /// {0} comments
    public static var searchCommentsMany: String { Strings.get("SearchCommentsMany") }

    /// {1} {0}
    public static var searchRowDate: String { Strings.get("SearchRowDate") }

    /// MMMM d
    public static var searchDayFormat: String { Strings.get("SearchDayFormat") }

    /// select
    public static var keysPick: String { Strings.get("KeysPick") }

    /// group
    public static var searchKeyGroup: String { Strings.get("SearchKeyGroup") }

    /// back
    public static var searchKeyBack: String { Strings.get("SearchKeyBack") }

    /// return
    public static var searchKeyRestore: String { Strings.get("SearchKeyRestore") }

    /// “{0}”
    public static var searchQuoted: String { Strings.get("SearchQuoted") }

    /// new release
    public static var keysNewRelease: String { Strings.get("KeysNewRelease") }

    /// new goal
    public static var keysNewGoal: String { Strings.get("KeysNewGoal") }

    /// comment
    public static var keysComment: String { Strings.get("KeysComment") }

    /// allow once
    public static var keysAllowOnce: String { Strings.get("KeysAllowOnce") }

    /// refuse
    public static var keysRefuse: String { Strings.get("KeysRefuse") }

    /// later
    public static var keysLater: String { Strings.get("KeysLater") }

    /// Permission
    public static var guardCaption: String { Strings.get("GuardCaption") }

    /// waits {0}
    public static var guardWaits: String { Strings.get("GuardWaits") }

    /// expires in {0}
    public static var guardExpires: String { Strings.get("GuardExpires") }

    /// Command
    public static var guardCommand: String { Strings.get("GuardCommand") }

    /// Where
    public static var guardWhere: String { Strings.get("GuardWhere") }

    /// branch {0}
    public static var guardBranch: String { Strings.get("GuardBranch") }

    /// Cannot undo
    public static var guardLoses: String { Strings.get("GuardLoses") }

    /// the commits go to the server; only a new commit takes them back
    public static var guardLosesPush: String { Strings.get("GuardLosesPush") }

    /// changes that were not committed are lost
    public static var guardLosesReset: String { Strings.get("GuardLosesReset") }

    /// files that git does not track are deleted
    public static var guardLosesClean: String { Strings.get("GuardLosesClean") }

    /// the whole folder is deleted, past the bin
    public static var guardLosesTree: String { Strings.get("GuardLosesTree") }

    /// files outside the project folder are deleted
    public static var guardLosesOutside: String { Strings.get("GuardLosesOutside") }

    /// Agents
    public static var branchAgents: String { Strings.get("BranchAgents") }

    /// {0} · {1}
    public static var branchTip: String { Strings.get("BranchTip") }

    /// stopped {0}
    public static var chipStoppedOne: String { Strings.get("ChipStoppedOne") }

    /// stopped {0}
    public static var chipStoppedMany: String { Strings.get("ChipStoppedMany") }

    /// asks {0}
    public static var chipAsksOne: String { Strings.get("ChipAsksOne") }

    /// ask {0}
    public static var chipAsksMany: String { Strings.get("ChipAsksMany") }

    /// free {0}
    public static var chipFreeOne: String { Strings.get("ChipFreeOne") }

    /// free {0}
    public static var chipFreeMany: String { Strings.get("ChipFreeMany") }

    /// working {0}
    public static var chipWorkingOne: String { Strings.get("ChipWorkingOne") }

    /// working {0}
    public static var chipWorkingMany: String { Strings.get("ChipWorkingMany") }

    /// done
    public static var dashViewDone: String { Strings.get("DashViewDone") }

    /// spend
    public static var dashViewSpend: String { Strings.get("DashViewSpend") }

    /// spend
    public static var keysSpend: String { Strings.get("KeysSpend") }

    /// done
    public static var keysDoneView: String { Strings.get("KeysDoneView") }

    /// to done
    public static var keysBackToDone: String { Strings.get("KeysBackToDone") }

    /// day
    public static var deckScaleDay: String { Strings.get("DeckScaleDay") }

    /// month
    public static var deckScaleMonth: String { Strings.get("DeckScaleMonth") }

    /// Empty. Drag a release here.
    public static var deckMonthEmpty: String { Strings.get("DeckMonthEmpty") }

    /// criteria {0} of {1} · cards {2} of {3}
    public static var deckReleaseLine: String { Strings.get("DeckReleaseLine") }

    /// shipped {0}
    public static var deckReleaseShipped: String { Strings.get("DeckReleaseShipped") }

    /// rename
    public static var keysRename: String { Strings.get("KeysRename") }

    /// window
    public static var keysWindow: String { Strings.get("KeysWindow") }

    /// Spend over 7 days
    public static var dashSpendWeek: String { Strings.get("DashSpendWeek") }

    /// Spend over 30 days
    public static var dashSpendMonth: String { Strings.get("DashSpendMonth") }

    /// 30 days
    public static var dashSpendScaleMonth: String { Strings.get("DashSpendScaleMonth") }

    /// Environments
    public static var dashSpendEnvironments: String { Strings.get("DashSpendEnvironments") }

    /// The spend log has nothing for these days. It counts from December 1, from the logs of Cla...
    public static var dashSpendEmpty: String { Strings.get("DashSpendEmpty") }

    /// {0} M
    public static var spendMillions: String { Strings.get("SpendMillions") }

    /// Reading the Claude Code logs since December 1…
    public static var spendReading: String { Strings.get("SpendReading") }

    /// Decks
    public static var spendHeadDecks: String { Strings.get("SpendHeadDecks") }

    /// Releases
    public static var spendHeadReleases: String { Strings.get("SpendHeadReleases") }

    /// Skills
    public static var spendHeadSkills: String { Strings.get("SpendHeadSkills") }

    /// Subagents
    public static var spendHeadAgents: String { Strings.get("SpendHeadAgents") }

    /// million tokens
    public static var spendUnitTokens: String { Strings.get("SpendUnitTokens") }

    /// share
    public static var spendUnitShare: String { Strings.get("SpendUnitShare") }

    /// new agent
    public static var keysNewAgent: String { Strings.get("KeysNewAgent") }

    /// open whole
    public static var keysWhole: String { Strings.get("KeysWhole") }

    /// change
    public static var officeChangeRelease: String { Strings.get("OfficeChangeRelease") }

    /// allow in this session
    public static var keysAllowSession: String { Strings.get("KeysAllowSession") }
}
