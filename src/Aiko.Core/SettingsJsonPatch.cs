using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core;

/// Adding and removing our one line in the Claude Code settings file. Text in, text out:
/// reading and writing the file, and its backup, belong to the app.
///
/// Two rules the spike taught us. First, find our key by parsing the JSON, never by matching
/// text: a search string assembled in the wrong order silently matches nothing. Second, if the
/// user already has a status line, keep it — the bridge calls it and shows its output.
///
/// A line is ours when it runs the bridge program, and the platform says how that program file
/// is named.
public static class SettingsJsonPatch
{
    public const string StatusLineKey = "statusLine";
    public const string WrappedKey = "aikoWrappedStatusLine";
    public const string EnabledPluginsKey = "enabledPlugins";
    public const string ExtraMarketplacesKey = "extraKnownMarketplaces";
    public const string PermissionsKey = "permissions";
    public const string AllowKey = "allow";

    private static readonly JsonSerializerOptions Formatting = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static bool TryAddBridge(PlatformConventions platform, string settingsJson, string bridgeCommand, out string patched)
    {
        patched = settingsJson;
        if (string.IsNullOrWhiteSpace(bridgeCommand))
        {
            return false;
        }

        if (!TryParseObject(settingsJson, out var root))
        {
            return false;
        }

        var ours = JsonNode.Parse($$"""
            { "type": "command", "command": {{JsonSerializer.Serialize(bridgeCommand)}} }
            """)!;

        // A line kept aside that turns out to be ours is rubbish an older Aiko left behind when it
        // failed to recognise itself after a reinstall. Putting it back on removal would hand the
        // user a status line running a bridge that is gone.
        var cleaned = false;
        if (root!.TryGetPropertyValue(WrappedKey, out var alreadyAside)
            && BridgeCommand.IsAiko(platform, CommandIn(alreadyAside)))
        {
            root.Remove(WrappedKey);
            cleaned = true;
        }

        if (root.TryGetPropertyValue(StatusLineKey, out var existing) && existing is not null)
        {
            var existingCommand = CommandIn(existing);
            if (BridgeCommand.IsAiko(platform, existingCommand))
            {
                // Ours already. Same text means there is nothing to do; different text means the
                // install path or the shell changed, and it is replaced rather than kept aside.
                if (existingCommand == bridgeCommand && !cleaned)
                {
                    return false;
                }
            }
            else
            {
                // Somebody else's status line is kept aside, so removing Aiko can put it back.
                root[WrappedKey] = existing.DeepClone();
            }
        }

        root[StatusLineKey] = ours;
        patched = Write(root);
        return true;
    }

    public const string HooksKey = "hooks";
    public const string SessionStartKey = "SessionStart";

    /// Adds the bridge as a SessionStart hook, beside any hooks the person has.
    ///
    /// Hooks are a list of groups, each with its own list of commands. Ours goes in a group of its
    /// own, so a group the person wrote is never edited. A hook of ours with an old path is
    /// replaced, the same way the status line is.
    public static bool TryAddSessionHook(PlatformConventions platform, string settingsJson, string hookCommand, out string patched)
    {
        patched = settingsJson;
        if (string.IsNullOrWhiteSpace(hookCommand) || !TryParseObject(settingsJson, out var root))
        {
            return false;
        }

        if (root!.TryGetPropertyValue(HooksKey, out var hooksNode) && hooksNode is not null and not JsonObject)
        {
            // Something that is not an object. Claude Code would not read it either; not ours to fix.
            return false;
        }

        var hooks = hooksNode as JsonObject;
        if (hooks is not null
            && hooks.TryGetPropertyValue(SessionStartKey, out var existing)
            && existing is not null and not JsonArray)
        {
            return false;
        }

        var ours = hooks?[SessionStartKey] is JsonArray present ? OurHookCommands(platform, present).ToList() : [];
        if (ours.Count == 1 && ours[0] == hookCommand)
        {
            return false;
        }

        if (hooks is null)
        {
            hooks = [];
            root[HooksKey] = hooks;
        }

        if (hooks[SessionStartKey] is not JsonArray groups)
        {
            groups = [];
            hooks[SessionStartKey] = groups;
        }

        RemoveOurHooks(platform, groups);
        groups.Add(JsonNode.Parse($$"""
            { "hooks": [ { "type": "command", "command": {{JsonSerializer.Serialize(hookCommand)}} } ] }
            """));

        patched = Write(root);
        return true;
    }

    public static bool HasOurSessionHook(PlatformConventions platform, string settingsJson) =>
        TryParseObject(settingsJson, out var root)
        && SessionStartGroups(root!) is { } groups
        && OurHookCommands(platform, groups).Any();

    public static bool TryRemoveBridge(PlatformConventions platform, string settingsJson, out string restored)
    {
        restored = settingsJson;
        if (!TryParseObject(settingsJson, out var root))
        {
            return false;
        }

        // The hook goes whenever Aiko leaves a file, with or without a status line of ours in it.
        var hookRemoved = RemoveSessionHook(platform, root!);

        if (!root!.ContainsKey(StatusLineKey) && !root.ContainsKey(WrappedKey))
        {
            if (hookRemoved)
            {
                restored = Write(root);
            }

            return hookRemoved;
        }

        // A line kept aside that is ours was never the user's: it is left over from an older Aiko
        // that did not recognise itself. It is dropped, not restored.
        if (root.TryGetPropertyValue(WrappedKey, out var wrapped)
            && wrapped is not null
            && !BridgeCommand.IsAiko(platform, CommandIn(wrapped)))
        {
            root[StatusLineKey] = wrapped.DeepClone();
            root.Remove(WrappedKey);
        }
        else
        {
            root.Remove(WrappedKey);
            root.Remove(StatusLineKey);
        }

        restored = Write(root);
        return true;
    }

    /// Takes Aiko's plugins and its marketplace out of the file (D-205). Without these keys Claude
    /// Code loads none of them, even while its own copies of the plugins are still on disk. Other
    /// plugins and marketplaces stay as they are.
    public static bool TryRemovePlugins(string settingsJson, out string restored)
    {
        restored = settingsJson;
        if (!TryParseObject(settingsJson, out var root))
        {
            return false;
        }

        var changed = false;
        if (root![EnabledPluginsKey] is JsonObject enabled)
        {
            foreach (var id in enabled.Select(p => p.Key).Where(AikoMarketplace.IsOurs).ToList())
            {
                changed |= enabled.Remove(id);
            }
        }

        if (root[ExtraMarketplacesKey] is JsonObject marketplaces)
        {
            changed |= marketplaces.Remove(AikoMarketplace.Name);
        }

        if (!changed)
        {
            return false;
        }

        DropIfEmpty(root, EnabledPluginsKey);
        DropIfEmpty(root, ExtraMarketplacesKey);
        restored = Write(root);
        return true;
    }

    /// The rule that lets the model call the memory tools without a question (D-279). Claude Code
    /// asks about every tool of a plugin server, and a memory that asks is not written silently.
    /// Added when the memory is turned on in an environment and taken out when it is turned off.
    ///
    /// Only our own rule is touched. A "permissions" or an "allow" of a shape we do not know is
    /// left as it is, and then nothing is added.
    public static bool TrySetMemoryPermission(string settingsJson, bool allowed, out string patched) =>
        TrySetPermission(settingsJson, PersonaPlugin.MemoryPermission, allowed, out patched);

    /// The rule for the Office tools, the same way: added where the environment has an Office.
    public static bool TrySetOfficePermission(string settingsJson, bool allowed, out string patched) =>
        TrySetPermission(settingsJson, Office.OfficePlugin.Permission, allowed, out patched);

    /// Sets the line of ours in claudeMdExcludes (D-543): entry is the line the environment needs,
    /// or null for none. A line of ours for another home folder is replaced, the lines of the
    /// person stay, and a list of a shape we do not know is left as it is.
    public static bool TrySetClaudeMdExclude(string settingsJson, string? entry, out string patched)
    {
        patched = settingsJson;
        if (!TryParseObject(settingsJson, out var root) || root![ClaudeMdExclude.Key] is not (null or JsonArray))
        {
            return false;
        }

        var list = root[ClaudeMdExclude.Key] as JsonArray;
        var stale = list?.Where(node => ClaudeMdExclude.IsOurs(Text(node)) && Text(node) != entry).ToList() ?? [];
        var missing = entry is not null && list?.Any(node => Text(node) == entry) != true;
        if (stale.Count == 0 && !missing)
        {
            return false;
        }

        if (list is null)
        {
            root[ClaudeMdExclude.Key] = list = [];
        }

        foreach (var node in stale)
        {
            list.Remove(node);
        }

        if (missing)
        {
            list.Add(entry);
        }

        if (list.Count == 0)
        {
            root.Remove(ClaudeMdExclude.Key);
        }

        patched = Write(root);
        return true;
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    public static bool HasMemoryPermission(string settingsJson) =>
        TryParseObject(settingsJson, out var root) && OurPermissions(root!, PersonaPlugin.MemoryPermission).Any();

    public static bool HasOfficePermission(string settingsJson) =>
        TryParseObject(settingsJson, out var root) && OurPermissions(root!, Office.OfficePlugin.Permission).Any();

    private static bool TrySetPermission(string settingsJson, string rule, bool allowed, out string patched)
    {
        patched = settingsJson;
        if (!TryParseObject(settingsJson, out var root)
            || !(allowed ? AddPermission(root!, rule) : RemovePermission(root!, rule)))
        {
            return false;
        }

        patched = Write(root!);
        return true;
    }

    private static bool AddPermission(JsonObject root, string rule)
    {
        if (root[PermissionsKey] is not (null or JsonObject)
            || root[PermissionsKey]?[AllowKey] is not (null or JsonArray)
            || OurPermissions(root, rule).Any())
        {
            return false;
        }

        if (root[PermissionsKey] is not JsonObject permissions)
        {
            root[PermissionsKey] = permissions = [];
        }

        if (permissions[AllowKey] is not JsonArray allow)
        {
            permissions[AllowKey] = allow = [];
        }

        allow.Add(rule);
        return true;
    }

    private static bool RemovePermission(JsonObject root, string rule)
    {
        var ours = OurPermissions(root, rule).ToList();
        if (ours.Count == 0)
        {
            return false;
        }

        var permissions = (JsonObject)root[PermissionsKey]!;
        var allow = (JsonArray)permissions[AllowKey]!;
        foreach (var node in ours)
        {
            allow.Remove(node);
        }

        // Keys Aiko may have made itself. Left empty they would be litter in the person's file.
        if (allow.Count == 0)
        {
            permissions.Remove(AllowKey);
        }

        DropIfEmpty(root, PermissionsKey);
        return true;
    }

    private static IEnumerable<JsonNode> OurPermissions(JsonObject root, string rule) =>
        root[PermissionsKey] is JsonObject permissions && permissions[AllowKey] is JsonArray allow
            ? allow.OfType<JsonValue>()
                .Where(node => node.TryGetValue<string>(out var text) && text == rule)
            : [];

    /// "claude plugin uninstall" writes an empty enabledPlugins back after Aiko took its own keys
    /// out. Called only for a folder where it just ran.
    public static bool TryDropEmptyPluginKeys(string settingsJson, out string restored)
    {
        restored = settingsJson;
        if (!TryParseObject(settingsJson, out var root))
        {
            return false;
        }

        var enabled = DropIfEmpty(root!, EnabledPluginsKey);
        var marketplaces = DropIfEmpty(root!, ExtraMarketplacesKey);
        if (!enabled && !marketplaces)
        {
            return false;
        }

        restored = Write(root!);
        return true;
    }

    /// Anything of Aiko's in the file. The backup lives while this is true.
    public static bool HasAnyAikoEntries(PlatformConventions platform, string settingsJson)
    {
        if (!TryParseObject(settingsJson, out var root))
        {
            return false;
        }

        return BridgeCommand.IsAiko(platform, CommandIn(root![StatusLineKey]))
            || root.ContainsKey(WrappedKey)
            || (SessionStartGroups(root) is { } groups && OurHookCommands(platform, groups).Any())
            || (root[EnabledPluginsKey] is JsonObject enabled && enabled.Any(p => AikoMarketplace.IsOurs(p.Key)))
            || (root[ExtraMarketplacesKey] is JsonObject marketplaces && marketplaces.ContainsKey(AikoMarketplace.Name))
            || OurPermissions(root, PersonaPlugin.MemoryPermission).Any()
            || OurPermissions(root, Office.OfficePlugin.Permission).Any()
            || (root[ClaudeMdExclude.Key] is JsonArray excludes && excludes.Any(node => ClaudeMdExclude.IsOurs(Text(node))));
    }

    private static bool DropIfEmpty(JsonObject root, string key) =>
        root[key] is JsonObject { Count: 0 } && root.Remove(key);

    /// Whether the status line in this file is ours, whatever path or shell it names.
    public static bool HasOurLine(PlatformConventions platform, string settingsJson) =>
        TryParseObject(settingsJson, out var root)
        && root!.TryGetPropertyValue(StatusLineKey, out var line)
        && BridgeCommand.IsAiko(platform, CommandIn(line));

    /// The output style the person picked for themselves, if any. While the persona is on, its style
    /// wins over this one, and the settings page has to say so (D-207). Aiko never changes the key.
    public static string? UserOutputStyle(string settingsJson) =>
        TryParseObject(settingsJson, out var root)
        && root!.TryGetPropertyValue("outputStyle", out var style)
        && style is JsonValue value
        && value.TryGetValue<string>(out var name)
        && !string.IsNullOrWhiteSpace(name)
        && !name.Equals("default", StringComparison.OrdinalIgnoreCase)
        && !IsPersonaStyle(name)
            ? name
            : null;

    private static bool IsPersonaStyle(string name) =>
        name.Equals(PersonaPrompt.StyleName, StringComparison.OrdinalIgnoreCase)
        || name.Equals($"{PersonaPlugin.Name}:{PersonaPrompt.StyleName}", StringComparison.OrdinalIgnoreCase);

    /// What the bridge should call after doing its own work, if anything.
    public static string? ReadWrappedCommand(string settingsJson)
    {
        if (!TryParseObject(settingsJson, out var root)
            || !root!.TryGetPropertyValue(WrappedKey, out var wrapped)
            || wrapped is not JsonObject wrappedObject)
        {
            return null;
        }

        return wrappedObject.TryGetPropertyValue("command", out var command) ? command?.GetValue<string>() : null;
    }

    private static JsonArray? SessionStartGroups(JsonObject root) =>
        root.TryGetPropertyValue(HooksKey, out var hooks) && hooks is JsonObject hooksObject
        && hooksObject.TryGetPropertyValue(SessionStartKey, out var groups)
            ? groups as JsonArray
            : null;

    private static IEnumerable<string> OurHookCommands(PlatformConventions platform, JsonArray groups) =>
        groups
            .OfType<JsonObject>()
            .SelectMany(group => group.TryGetPropertyValue(HooksKey, out var list) && list is JsonArray array
                ? array.OfType<JsonObject>()
                : [])
            .Select(hook => CommandIn(hook))
            .Where(command => BridgeCommand.IsAiko(platform, command))
            .Select(command => command!);

    /// Takes our commands out of every group, then drops the groups, the SessionStart list and the
    /// hooks object that are left empty because of it. A group the person wrote keeps everything else.
    private static bool RemoveSessionHook(PlatformConventions platform, JsonObject root)
    {
        if (SessionStartGroups(root) is not { } groups || !OurHookCommands(platform, groups).Any())
        {
            return false;
        }

        RemoveOurHooks(platform, groups);

        var hooks = (JsonObject)root[HooksKey]!;
        if (groups.Count == 0)
        {
            hooks.Remove(SessionStartKey);
        }

        if (hooks.Count == 0)
        {
            root.Remove(HooksKey);
        }

        return true;
    }

    private static void RemoveOurHooks(PlatformConventions platform, JsonArray groups)
    {
        foreach (var group in groups.OfType<JsonObject>().ToList())
        {
            if (!group.TryGetPropertyValue(HooksKey, out var list) || list is not JsonArray commands)
            {
                continue;
            }

            var had = commands.Count;
            foreach (var hook in commands.OfType<JsonObject>().Where(h => BridgeCommand.IsAiko(platform, CommandIn(h))).ToList())
            {
                commands.Remove(hook);
            }

            if (commands.Count == 0 && had > 0)
            {
                groups.Remove(group);
            }
        }
    }

    /// The command a status line object runs, or null when the node is not such an object.
    private static string? CommandIn(JsonNode? statusLine)
    {
        if (statusLine is not JsonObject line
            || !line.TryGetPropertyValue("command", out var command)
            || command is null)
        {
            return null;
        }

        try
        {
            return command.GetValue<string>();
        }
        catch (InvalidOperationException)
        {
            // The key holds something that is not a string. Not ours, and not our business.
            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static bool TryParseObject(string json, out JsonObject? root)
    {
        root = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            root = JsonNode.Parse(json) as JsonObject;
            return root is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string Write(JsonObject root) =>
        root.ToJsonString(Formatting) + Environment.NewLine;
}
