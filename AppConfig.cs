using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace AntiAFK;

public class AppConfig
{
    public string Language { get; set; } = "en"; // Default: English ("en"), optional: "zh"
    public bool OnlyRoblox { get; set; } = true;
    public int IntervalSec { get; set; } = 900;
    public int JitterSec { get; set; } = 0;
    public string DispatchMode { get; set; } = "brief_fg"; // brief_fg | fg_click
    public bool MinimizeAfter { get; set; } = true;
    public string ActionMode { get; set; } = "key"; // key | click
    public string KeyName { get; set; } = "Space";
    public int HoldMs { get; set; } = 80;
    public double XRatio { get; set; } = 0.5;
    public double YRatio { get; set; } = 0.5;
    public List<string> HotkeyModifiers { get; set; } = new() { "Ctrl", "Shift" };
    public string HotkeyKey { get; set; } = "F8";
    public string ThemeMode { get; set; } = "dark"; // dark | light | custom
    public Dictionary<string, string> CustomColors { get; set; } = ThemeEngine.CreateDefaultCustomColors();

    private static string ConfigFilePath =>
        Path.Combine(AppContext.BaseDirectory, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                string json = File.ReadAllText(ConfigFilePath);
                var loaded = JsonSerializer.Deserialize<AppConfig>(json);
                if (loaded != null)
                    return loaded.Sanitize();
            }
        }
        catch
        {
            // Fallback to default
        }
        return new AppConfig().Sanitize();
    }

    public void Save()
    {
        try
        {
            var sanitized = Sanitize();
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(ConfigFilePath, JsonSerializer.Serialize(sanitized, options));
        }
        catch
        {
            // Ignore write errors
        }
    }

    public AppConfig Sanitize()
    {
        Language = Language is "en" or "zh" ? Language : "en";
        IntervalSec = Math.Max(0, IntervalSec);
        JitterSec = Math.Clamp(JitterSec, 0, 60);
        DispatchMode = DispatchMode is "brief_fg" or "fg_click" ? DispatchMode : "brief_fg";
        ActionMode = ActionMode is "key" or "click" ? ActionMode : "key";
        KeyName = KeyName is "Space" or "W" or "A" or "S" or "D" ? KeyName : "Space";
        HoldMs = Math.Clamp(HoldMs, 20, 2000);
        XRatio = Math.Round(Math.Clamp(XRatio, 0.05, 0.95), 3);
        YRatio = Math.Round(Math.Clamp(YRatio, 0.05, 0.95), 3);

        var allowedMods = new[] { "Ctrl", "Shift", "Alt" };
        HotkeyModifiers = (HotkeyModifiers ?? new List<string>())
            .Where(m => allowedMods.Contains(m))
            .Distinct()
            .ToList();
        if (HotkeyModifiers.Count == 0)
            HotkeyModifiers = new List<string> { "Ctrl", "Shift" };

        var allowedKeys = new[] { "F6", "F7", "F8", "F9", "F10", "F11", "F12", "Q", "X", "Z" };
        if (!allowedKeys.Contains(HotkeyKey))
            HotkeyKey = "F8";

        if (ThemeMode is not ("dark" or "light" or "custom"))
            ThemeMode = "dark";

        var defaults = ThemeEngine.CreateDefaultCustomColors();
        CustomColors ??= new Dictionary<string, string>();
        foreach (var kv in defaults)
        {
            string val = CustomColors.TryGetValue(kv.Key, out var existing) ? existing : kv.Value;
            CustomColors[kv.Key] = ThemeEngine.NormalizeHex(val, kv.Value);
        }

        return this;
    }
}

public static class ThemeEngine
{
    private static readonly Regex HexRegex = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    public static Dictionary<string, string> CreateDefaultCustomColors() => new()
    {
        ["Primary"] = "#FAFAFA",
        ["Secondary"] = "#22222B",
        ["Accent"] = "#A1A1AA",
        ["BgRoot"] = "#0A0A0D",
        ["BgCard"] = "#131318",
        ["TextPrimary"] = "#FAFAFA"
    };

    public static string NormalizeHex(string? input, string fallback = "#FAFAFA")
    {
        if (string.IsNullOrWhiteSpace(input))
            return fallback;
        string s = input.Trim();
        if (!s.StartsWith('#'))
            s = "#" + s;
        return HexRegex.IsMatch(s) ? s.ToUpperInvariant() : fallback;
    }

    public static Color ParseColor(string hex) =>
        (Color)ColorConverter.ConvertFromString(NormalizeHex(hex));

    public static Color Blend(Color c1, Color c2, double ratio)
    {
        ratio = Math.Clamp(ratio, 0.0, 1.0);
        byte r = (byte)(c1.R + (c2.R - c1.R) * ratio);
        byte g = (byte)(c1.G + (c2.G - c1.G) * ratio);
        byte b = (byte)(c1.B + (c2.B - c1.B) * ratio);
        return Color.FromRgb(r, g, b);
    }

    public static bool IsDark(Color c)
    {
        double lum = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        return lum < 138.0;
    }

    public static Color ContrastText(Color bg) =>
        IsDark(bg) ? Color.FromRgb(0xFA, 0xFA, 0xFA) : Color.FromRgb(0x09, 0x09, 0x0B);

    public static void ApplyTheme(ResourceDictionary resources, string mode, Dictionary<string, string> custom)
    {
        Color bgRoot, bgSidebar, bgCard, bgInput, bgHover, borderSubtle, borderFocus;
        Color primary, primaryHover, secondary, secondaryHover, accent, textPrimary, textSecondary, islandBg;

        if (mode == "light")
        {
            bgRoot = ParseColor("#F4F4F5");
            bgSidebar = ParseColor("#ECECEF");
            bgCard = ParseColor("#FFFFFF");
            bgInput = ParseColor("#F4F4F5");
            bgHover = ParseColor("#E4E4E7");
            borderSubtle = ParseColor("#D4D4D8");
            borderFocus = ParseColor("#A1A1AA");

            primary = ParseColor("#18181B");
            primaryHover = ParseColor("#27272A");
            secondary = ParseColor("#E4E4E7");
            secondaryHover = ParseColor("#D4D4D8");
            accent = ParseColor("#52525B");

            textPrimary = ParseColor("#09090B");
            textSecondary = ParseColor("#52525B");
            islandBg = ParseColor("#18181B");
        }
        else if (mode == "custom")
        {
            primary = ParseColor(custom.GetValueOrDefault("Primary", "#FAFAFA"));
            secondary = ParseColor(custom.GetValueOrDefault("Secondary", "#22222B"));
            accent = ParseColor(custom.GetValueOrDefault("Accent", "#A1A1AA"));
            bgRoot = ParseColor(custom.GetValueOrDefault("BgRoot", "#0A0A0D"));
            bgCard = ParseColor(custom.GetValueOrDefault("BgCard", "#131318"));
            textPrimary = ParseColor(custom.GetValueOrDefault("TextPrimary", "#FAFAFA"));

            bool darkCard = IsDark(bgCard);
            if (darkCard)
            {
                bgSidebar = Blend(bgRoot, Colors.Black, 0.25);
                bgInput = Blend(bgCard, Colors.White, 0.04);
                bgHover = Blend(bgCard, Colors.White, 0.08);
                borderSubtle = Blend(bgCard, Colors.White, 0.14);
                borderFocus = Blend(bgCard, Colors.White, 0.28);
                textSecondary = Blend(textPrimary, bgCard, 0.42);
                islandBg = Blend(bgRoot, Colors.Black, 0.45);
            }
            else
            {
                bgSidebar = Blend(bgRoot, Colors.Black, 0.04);
                bgInput = Blend(bgCard, Colors.Black, 0.04);
                bgHover = Blend(bgCard, Colors.Black, 0.08);
                borderSubtle = Blend(bgCard, Colors.Black, 0.15);
                borderFocus = Blend(bgCard, Colors.Black, 0.30);
                textSecondary = Blend(textPrimary, bgCard, 0.42);
                islandBg = ParseColor("#18181B");
            }

            primaryHover = Blend(primary, IsDark(primary) ? Colors.White : Colors.Black, 0.12);
            secondaryHover = Blend(secondary, IsDark(secondary) ? Colors.White : Colors.Black, 0.12);
        }
        else
        {
            bgRoot = ParseColor("#0A0A0D");
            bgSidebar = ParseColor("#0E0E12");
            bgCard = ParseColor("#131318");
            bgInput = ParseColor("#18181F");
            bgHover = ParseColor("#202029");
            borderSubtle = ParseColor("#24242D");
            borderFocus = ParseColor("#52525E");

            primary = ParseColor("#FAFAFA");
            primaryHover = ParseColor("#E4E4E7");
            secondary = ParseColor("#22222B");
            secondaryHover = ParseColor("#2C2C37");
            accent = ParseColor("#A1A1AA");

            textPrimary = ParseColor("#FAFAFA");
            textSecondary = ParseColor("#8E8E98");
            islandBg = ParseColor("#08080A");
        }

        resources["BgRootBrush"] = new SolidColorBrush(bgRoot);
        resources["BgSidebarBrush"] = new SolidColorBrush(bgSidebar);
        resources["BgCardBrush"] = new SolidColorBrush(bgCard);
        resources["BgInputBrush"] = new SolidColorBrush(bgInput);
        resources["BgHoverBrush"] = new SolidColorBrush(bgHover);
        resources["BorderSubtleBrush"] = new SolidColorBrush(borderSubtle);
        resources["BorderFocusBrush"] = new SolidColorBrush(borderFocus);

        resources["PrimaryBrush"] = new SolidColorBrush(primary);
        resources["PrimaryHoverBrush"] = new SolidColorBrush(primaryHover);
        resources["PrimaryTextBrush"] = new SolidColorBrush(ContrastText(primary));

        resources["SecondaryBrush"] = new SolidColorBrush(secondary);
        resources["SecondaryHoverBrush"] = new SolidColorBrush(secondaryHover);
        resources["SecondaryTextBrush"] = new SolidColorBrush(ContrastText(secondary));

        resources["AccentBrush"] = new SolidColorBrush(accent);
        resources["TextPrimaryBrush"] = new SolidColorBrush(textPrimary);
        resources["TextSecondaryBrush"] = new SolidColorBrush(textSecondary);

        resources["IslandBgBrush"] = new SolidColorBrush(islandBg);
        resources["IslandTextBrush"] = new SolidColorBrush(ContrastText(islandBg));
        resources["DropdownSurfaceBrush"] = new SolidColorBrush(ParseColor("#232329"));
        resources["DropdownSurfaceHoverBrush"] = new SolidColorBrush(ParseColor("#2C2C34"));
        resources["DropdownPopupBrush"] = new SolidColorBrush(ParseColor("#26262D"));
        resources["DropdownItemHoverBrush"] = new SolidColorBrush(ParseColor("#363640"));
        resources["DropdownTextBrush"] = new SolidColorBrush(ParseColor("#FAFAFA"));
        resources["DropdownBorderBrush"] = new SolidColorBrush(ParseColor("#3A3A44"));

    }
}
