using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;

namespace SnipDog
{
    public sealed class PaletteEntry
    {
        public string Name { get; private set; }
        public string Hex { get; private set; }
        public Color Color { get; private set; }

        public PaletteEntry(string name, string hex)
        {
            Name = name;
            Hex = hex;
            Color = ColorTranslator.FromHtml(hex);
        }
    }

    public sealed class HotkeySpec
    {
        public uint Modifiers { get; private set; }
        public uint VirtualKey { get; private set; }
        public bool IsValid { get; private set; }

        public HotkeySpec(uint modifiers, uint virtualKey, bool isValid)
        {
            Modifiers = modifiers;
            VirtualKey = virtualKey;
            IsValid = isValid;
        }
    }

    public sealed class AppSettings
    {
        public Dictionary<string, string> Shortcuts { get; set; }
        public string UpdateRepo { get; set; }
        public bool AutoCheckUpdates { get; set; }
        public string AfterSnipAction { get; set; } // "minimized" (default), "open", "tray"
        public string Theme { get; set; }           // "system" (default), "light", "dark"
        public string SaveFolder { get; set; }      // "" = default (Pictures\SnipDog)
        public string FilenameFormat { get; set; }  // "" = default (SnipDog_{yyyy}{MM}{dd}_{HH}{mm}{ss})
        public string LastUpdateCheckUtc { get; set; }

        public AppSettings()
        {
            Shortcuts = new Dictionary<string, string>(AppConfig.DefaultShortcuts, StringComparer.OrdinalIgnoreCase);
            UpdateRepo = AppConfig.DefaultUpdateRepo;
            AutoCheckUpdates = true;
            AfterSnipAction = "minimized";
            Theme = ThemeManager.ModeSystem;
            SaveFolder = "";
            FilenameFormat = "";
            LastUpdateCheckUtc = "";
        }

        public AppSettings Clone()
        {
            var copy = new AppSettings
            {
                UpdateRepo = UpdateRepo,
                AutoCheckUpdates = AutoCheckUpdates,
                AfterSnipAction = AfterSnipAction,
                Theme = Theme,
                SaveFolder = SaveFolder,
                FilenameFormat = FilenameFormat,
                LastUpdateCheckUtc = LastUpdateCheckUtc,
                Shortcuts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            };
            foreach (var kv in Shortcuts)
            {
                copy.Shortcuts[kv.Key] = kv.Value;
            }
            return copy;
        }
    }

    public static class AppConfig
    {
        public const string AppName = "SnipDog";
        public const string Version = "1.0.13";
        public const string DefaultUpdateRepo = "placson07/snipdog";
#if STORE_BUILD
        public const bool IsStoreBuild = true;
#else
        public const bool IsStoreBuild = false;
#endif
        public const string SupportUrl = "https://ko-fi.com/placson07";
        public const string DirectDownloadUrl = "https://github.com/placson07/snipdog/releases/latest/download/SnipDog.zip";
        public const string StoreUrl = "https://apps.microsoft.com/detail/9MVV0R0X7G5B";
        public const string IssuesUrl = "https://github.com/placson07/snipdog/issues";
        public static string ShareUrl { get { return IsStoreBuild ? StoreUrl : DirectDownloadUrl; } }
        public static string BuildBugReportUrl()
        {
            string edition = IsStoreBuild ? "Microsoft Store" : "Standalone";
            string os = "";
            try { os = Environment.OSVersion.VersionString; } catch { }
            string body = "SnipDog v" + Version + " (" + edition + ")"
                + (string.IsNullOrEmpty(os) ? "" : " | " + os)
                + "\n\n**What happened:**\n\n\n**Steps to reproduce:**\n1. \n";
            return IssuesUrl + "/new?labels=bug&body=" + Uri.EscapeDataString(body);
        }
        public const string DefaultColorHex = "#E53935";
        public const string DefaultSizeKey = "M";
        public const string DefaultFilenameFormat = "SnipDog_{yyyy}{MM}{dd}_{HH}{mm}{ss}";

        public static readonly PaletteEntry[] Palette = new[]
        {
            new PaletteEntry("Red", "#E53935"),
            new PaletteEntry("Orange", "#FB8C00"),
            new PaletteEntry("Yellow", "#FDD835"),
            new PaletteEntry("Green", "#2E7D32"),
            new PaletteEntry("Blue", "#1E88E5"),
            new PaletteEntry("Slate", "#1F2937"),
            new PaletteEntry("White", "#FFFFFF"),
        };

        public static readonly Dictionary<string, int> StrokeSizes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "S", 2 },
            { "M", 5 },
            { "L", 9 },
        };

        public static readonly Dictionary<string, string> StrokeLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "S", "Thin (2px)" },
            { "M", "Medium (5px)" },
            { "L", "Thick (9px)" },
        };

        public static readonly Dictionary<string, int> StepRadii = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "S", 13 },
            { "M", 17 },
            { "L", 22 },
        };

        public static readonly Dictionary<string, int> TextSizes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "S", 14 },
            { "M", 20 },
            { "L", 28 },
        };

        public static readonly Dictionary<string, int> BlurStrengths = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "S", 8 },
            { "M", 14 },
            { "L", 22 },
        };

        public static readonly string[] GlobalShortcutKeys = new[]
        {
            "global_capture",
            "global_scroll_capture",
            "global_record_video",
            "global_color_picker",
        };

        public static readonly string[] EditorShortcutKeys = new[]
        {
            "new_snip",
            "scroll_snip",
            "record_video",
            "color_picker",
            "open_image",
            "grab_text",
            "copy",
            "copy_save",
            "undo",
            "redo",
            "tool_select",
            "tool_arrow",
            "tool_box",
            "tool_oval",
            "tool_step",
            "tool_highlight",
            "tool_text",
            "tool_crop",
        };

        public static readonly Dictionary<string, string> DefaultShortcuts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "global_capture", "Alt+Shift+S" },
            { "global_scroll_capture", "Alt+Shift+W" },
            { "global_record_video", "Alt+Shift+R" },
            { "global_color_picker", "Alt+Shift+C" },
            { "new_snip", "Ctrl+N" },
            { "scroll_snip", "Ctrl+Shift+W" },
            { "record_video", "Ctrl+Shift+R" },
            { "color_picker", "Ctrl+Shift+C" },
            { "open_image", "Ctrl+O" },
            { "grab_text", "Ctrl+Shift+O" },
            { "copy", "Ctrl+C" },
            { "copy_save", "Ctrl+S" },
            { "undo", "Ctrl+Z" },
            { "redo", "Ctrl+Y" },
            { "tool_select", "V" },
            { "tool_arrow", "A" },
            { "tool_box", "R" },
            { "tool_oval", "O" },
            { "tool_step", "N" },
            { "tool_highlight", "H" },
            { "tool_text", "T" },
            { "tool_crop", "C" },
        };

        public static readonly Dictionary<string, string> ShortcutLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "global_capture", "Capture Region (anywhere)" },
            { "global_scroll_capture", "Scroll Capture (anywhere)" },
            { "global_record_video", "Record Video (no audio, anywhere)" },
            { "global_color_picker", "Color Picker (anywhere)" },
            { "new_snip", "New Snip" },
            { "scroll_snip", "Scroll Snip" },
            { "record_video", "Record Video (no audio)" },
            { "color_picker", "Color Picker" },
            { "open_image", "Open Image" },
            { "grab_text", "Grab Text (Offline OCR)" },
            { "copy", "Copy to Clipboard" },
            { "copy_save", "Copy + Save PNG" },
            { "undo", "Undo" },
            { "redo", "Redo" },
            { "tool_select", "Tool: Select" },
            { "tool_arrow", "Tool: Arrow" },
            { "tool_box", "Tool: Box" },
            { "tool_oval", "Tool: Oval / Circle" },
            { "tool_step", "Tool: Step Badge" },
            { "tool_highlight", "Tool: Highlight / Redact" },
            { "tool_text", "Tool: Text" },
            { "tool_crop", "Tool: Crop" },
        };

        private static readonly Dictionary<string, uint> ModifierMap = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            { "alt", Win32.MOD_ALT },
            { "ctrl", Win32.MOD_CONTROL },
            { "control", Win32.MOD_CONTROL },
            { "shift", Win32.MOD_SHIFT },
            { "win", Win32.MOD_WIN },
            { "meta", Win32.MOD_WIN },
            { "super", Win32.MOD_WIN },
        };

        private static readonly Dictionary<string, uint> NamedVkMap = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            { "space", Win32.VK_SPACE },
            { "print", Win32.VK_SNAPSHOT },
            { "prtsc", Win32.VK_SNAPSHOT },
            { "prtscn", Win32.VK_SNAPSHOT },
            { "printscreen", Win32.VK_SNAPSHOT },
            { "sysreq", Win32.VK_SNAPSHOT },
            { "insert", 0x2D },
            { "ins", 0x2D },
            { "delete", 0x2E },
            { "del", 0x2E },
            { "home", 0x24 },
            { "end", 0x23 },
            { "pgup", 0x21 },
            { "pageup", 0x21 },
            { "pgdown", 0x22 },
            { "pagedown", 0x22 },
        };

        public static HotkeySpec ParseHotkey(string seq)
        {
            if (string.IsNullOrWhiteSpace(seq))
                return new HotkeySpec(0, 0, false);

            var rawParts = seq.Split('+');
            var parts = new List<string>(rawParts.Length);
            foreach (var p in rawParts)
            {
                var trimmed = p.Trim();
                if (trimmed.Length > 0) parts.Add(trimmed);
            }

            if (parts.Count < 2)
                return new HotkeySpec(0, 0, false);

            uint mods = 0;
            string keyToken = null;
            foreach (var part in parts)
            {
                uint m;
                if (ModifierMap.TryGetValue(part, out m))
                {
                    mods |= m;
                }
                else
                {
                    if (keyToken != null)
                        return new HotkeySpec(0, 0, false);
                    keyToken = part;
                }
            }

            if (mods == 0 || keyToken == null)
                return new HotkeySpec(0, 0, false);

            uint vk = 0;
            if (keyToken.Length == 1)
            {
                char ch = char.ToUpperInvariant(keyToken[0]);
                if (ch >= 'A' && ch <= 'Z') vk = ch;
                else if (ch >= '0' && ch <= '9') vk = ch;
                else return new HotkeySpec(0, 0, false);
            }
            else if (keyToken.Length >= 2 && (keyToken[0] == 'F' || keyToken[0] == 'f'))
            {
                int fNum;
                if (int.TryParse(keyToken.Substring(1), out fNum) && fNum >= 1 && fNum <= 24)
                {
                    vk = (uint)(0x70 + (fNum - 1));
                }
                else
                {
                    return new HotkeySpec(0, 0, false);
                }
            }
            else if (!NamedVkMap.TryGetValue(keyToken, out vk))
            {
                return new HotkeySpec(0, 0, false);
            }

            return new HotkeySpec(mods | Win32.MOD_NOREPEAT, vk, true);
        }

        public static string GetSaveDir()
        {
            string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (string.IsNullOrEmpty(pictures))
            {
                pictures = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures");
            }
            return Path.Combine(pictures, AppName);
        }

        public static string ResolveSaveDir(string configured = null)
        {
            string trimmed = configured == null ? "" : configured.Trim();
            if (trimmed.Length == 0) return GetSaveDir();
            try
            {
                return Path.GetFullPath(trimmed);
            }
            catch
            {
                return trimmed;
            }
        }

        public static string EnsureSaveDir(string directory = null)
        {
            string target = ResolveSaveDir(directory);
            Directory.CreateDirectory(target);
            return target;
        }

        public static string EnsureSaveDirWithFallback(string configured, out bool usedFallback, out string warning)
        {
            usedFallback = false;
            warning = "";
            string trimmed = configured == null ? "" : configured.Trim();
            if (trimmed.Length > 0)
            {
                try
                {
                    string target = Path.GetFullPath(trimmed);
                    Directory.CreateDirectory(target);
                    return target;
                }
                catch (Exception ex)
                {
                    usedFallback = true;
                    string fallback = EnsureSaveDir(null);
                    warning = "Custom folder unavailable (" + ex.Message + ") — saved to " + fallback;
                    return fallback;
                }
            }
            return EnsureSaveDir(null);
        }

        public static string ResolveFilenameFormat(string configured = null)
        {
            string trimmed = configured == null ? "" : configured.Trim();
            return trimmed.Length == 0 ? DefaultFilenameFormat : trimmed;
        }

        public static string FormatFilenameStem(string format, DateTime? now = null)
        {
            var dt = now ?? DateTime.Now;
            string tpl = ResolveFilenameFormat(format);
            // Strip optional trailing .png / .mp4 if the user typed one
            if (tpl.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || tpl.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                tpl = tpl.Substring(0, tpl.Length - 4);

            string stem = tpl
                .Replace("{date}", dt.ToString("yyyy-MM-dd"))
                .Replace("{time}", dt.ToString("HH-mm-ss"))
                .Replace("{yyyy}", dt.ToString("yyyy"))
                .Replace("{yy}", dt.ToString("yy"))
                .Replace("{MM}", dt.ToString("MM"))
                .Replace("{dd}", dt.ToString("dd"))
                .Replace("{HH}", dt.ToString("HH"))
                .Replace("{mm}", dt.ToString("mm"))
                .Replace("{ss}", dt.ToString("ss"));

            foreach (char bad in Path.GetInvalidFileNameChars())
            {
                stem = stem.Replace(bad, '_');
            }
            stem = stem.Trim().TrimEnd('.');
            if (stem.Length == 0)
            {
                stem = "SnipDog_" + dt.ToString("yyyyMMdd_HHmmss");
            }
            return stem;
        }

        public static string MakeFilename(string directory = null, DateTime? now = null, string format = null)
        {
            return MakeTimestampedFilename(directory, ".png", now, format);
        }

        public static string MakeVideoFilename(string directory = null, DateTime? now = null, string format = null)
        {
            return MakeTimestampedFilename(directory, ".mp4", now, format);
        }

        private static string MakeTimestampedFilename(string directory, string extension, DateTime? now, string format)
        {
            string stem = FormatFilenameStem(format, now);
            string filename = stem + extension;
            if (string.IsNullOrEmpty(directory))
                return filename;

            int counter = 1;
            while (File.Exists(Path.Combine(directory, filename)))
            {
                counter++;
                filename = stem + "_" + counter + extension;
            }
            return filename;
        }

        public static string GetSettingsPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(appData))
            {
                appData = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }
            return Path.Combine(appData, AppName, "settings.json");
        }
    }

    public sealed class SettingsStore
    {
        public string FilePath { get; private set; }

        public SettingsStore(string path = null)
        {
            FilePath = string.IsNullOrEmpty(path) ? AppConfig.GetSettingsPath() : path;
        }

        public AppSettings Load()
        {
            var settings = new AppSettings();
            if (!File.Exists(FilePath))
                return settings;

            try
            {
                string json = File.ReadAllText(FilePath);
                var ser = new JavaScriptSerializer();
                var raw = ser.Deserialize<Dictionary<string, object>>(json);
                if (raw == null) return settings;

                object scObj;
                if (raw.TryGetValue("shortcuts", out scObj) && scObj is Dictionary<string, object>)
                {
                    var saved = (Dictionary<string, object>)scObj;
                    foreach (var key in AppConfig.DefaultShortcuts.Keys)
                    {
                        object v;
                        if (saved.TryGetValue(key, out v) && v is string)
                        {
                            settings.Shortcuts[key] = ((string)v).Trim();
                        }
                    }
                }

                object repoObj;
                if (raw.TryGetValue("update_repo", out repoObj) && repoObj is string)
                {
                    string repo = ((string)repoObj).Trim();
                    if (repo.Length > 0)
                    {
                        settings.UpdateRepo = repo.Equals("placson07/snipdog-releases", StringComparison.OrdinalIgnoreCase)
                            ? AppConfig.DefaultUpdateRepo
                            : repo;
                    }
                }

                object autoObj;
                if (raw.TryGetValue("auto_check_updates", out autoObj) && autoObj is bool)
                {
                    settings.AutoCheckUpdates = (bool)autoObj;
                }

                object afterObj;
                if (raw.TryGetValue("after_snip_action", out afterObj) && afterObj is string)
                {
                    string mode = ((string)afterObj).Trim().ToLowerInvariant();
                    if (mode == "minimized" || mode == "open" || mode == "tray")
                        settings.AfterSnipAction = mode;
                }
                else
                {
                    object openAfterObj;
                    if (raw.TryGetValue("open_editor_after_snip", out openAfterObj) && openAfterObj is bool)
                    {
                        settings.AfterSnipAction = (bool)openAfterObj ? "open" : "minimized";
                    }
                }

                object themeObj;
                if (raw.TryGetValue("theme", out themeObj) && themeObj is string)
                {
                    settings.Theme = ThemeManager.NormalizeMode((string)themeObj);
                }

                object folderObj;
                if (raw.TryGetValue("save_folder", out folderObj) && folderObj is string)
                {
                    settings.SaveFolder = ((string)folderObj).Trim();
                }

                object fmtObj;
                if (raw.TryGetValue("filename_format", out fmtObj) && fmtObj is string)
                {
                    settings.FilenameFormat = ((string)fmtObj).Trim();
                }

                object lastObj;
                if (raw.TryGetValue("last_update_check_utc", out lastObj) && lastObj is string)
                {
                    settings.LastUpdateCheckUtc = ((string)lastObj).Trim();
                }
            }
            catch
            {
                return new AppSettings();
            }

            return settings;
        }

        public AppSettings Save(AppSettings settings)
        {
            string mode = (settings.AfterSnipAction ?? "minimized").Trim().ToLowerInvariant();
            if (mode != "minimized" && mode != "open" && mode != "tray") mode = "minimized";

            var normalized = new AppSettings
            {
                UpdateRepo = string.IsNullOrWhiteSpace(settings.UpdateRepo) ? AppConfig.DefaultUpdateRepo : settings.UpdateRepo.Trim(),
                AutoCheckUpdates = settings.AutoCheckUpdates,
                AfterSnipAction = mode,
                Theme = ThemeManager.NormalizeMode(settings.Theme),
                SaveFolder = settings.SaveFolder == null ? "" : settings.SaveFolder.Trim(),
                FilenameFormat = settings.FilenameFormat == null ? "" : settings.FilenameFormat.Trim(),
                LastUpdateCheckUtc = settings.LastUpdateCheckUtc ?? "",
                Shortcuts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            };

            foreach (var kv in AppConfig.DefaultShortcuts)
            {
                string val;
                if (settings.Shortcuts != null && settings.Shortcuts.TryGetValue(kv.Key, out val) && val != null)
                    normalized.Shortcuts[kv.Key] = val.Trim();
                else
                    normalized.Shortcuts[kv.Key] = kv.Value;
            }

            string dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var payload = new Dictionary<string, object>
            {
                { "shortcuts", normalized.Shortcuts },
                { "update_repo", normalized.UpdateRepo },
                { "auto_check_updates", normalized.AutoCheckUpdates },
                { "after_snip_action", normalized.AfterSnipAction },
                { "theme", normalized.Theme },
                { "save_folder", normalized.SaveFolder },
                { "filename_format", normalized.FilenameFormat },
                { "last_update_check_utc", normalized.LastUpdateCheckUtc }
            };

            var ser = new JavaScriptSerializer();
            string json = FormatJsonPretty(ser.Serialize(payload));
            File.WriteAllText(FilePath, json);
            return normalized;
        }

        public AppSettings ResetDefaults()
        {
            return Save(new AppSettings());
        }

        private static string FormatJsonPretty(string json)
        {
            var sb = new System.Text.StringBuilder(json.Length + 64);
            int indent = 0;
            bool inQuotes = false;
            bool escaped = false;

            foreach (char ch in json)
            {
                if (inQuotes)
                {
                    sb.Append(ch);
                    if (escaped) escaped = false;
                    else if (ch == '\\') escaped = true;
                    else if (ch == '"') inQuotes = false;
                    continue;
                }

                if (ch == '"')
                {
                    inQuotes = true;
                    sb.Append(ch);
                }
                else if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    indent++;
                    sb.Append(' ', indent * 2);
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.AppendLine();
                    indent = Math.Max(0, indent - 1);
                    sb.Append(' ', indent * 2);
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    sb.Append(' ', indent * 2);
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
