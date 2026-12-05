using System;

namespace NoteKeeping
{
    public class ThemeService
    {
        public string Theme { get; set; } = "default";
        public bool UseJournalTheme { get; set; } = true;
        public string? ActiveJournalTheme { get; private set; }

        public string? LayoutValue { get; private set; }
        public event Func<Task>? OnThemeChanged;

        public async Task SetTheme(string theme)
        {
            Theme = theme;
            if (OnThemeChanged != null)
            {
                await OnThemeChanged.Invoke();
            }
        }

        public async Task SetActiveJournalTheme(string? theme)
        {
            if (string.Equals(ActiveJournalTheme, theme, StringComparison.Ordinal))
            {
                return;
            }

            ActiveJournalTheme = theme;
            await NotifyChange();
        }

        public async Task SetLayoutValue(string value)
        {
            LayoutValue = value;
            await NotifyChange();
        }

        private async Task NotifyChange()
        {
            if (OnThemeChanged != null)
            {
                await OnThemeChanged.Invoke();
            }
        }

        public string BgColor => GetBgColor(Theme);
        public string TextColor => GetTextColor(Theme);
        public string AccentColor => GetAccentColor(Theme);
        public string BorderColor => GetBorderColor(Theme);
        public string ShadowColor => GetShadowColor(Theme);

        public string GetJournalThemeId(string? theme) => theme switch
        {
            "rose" or "default" => "rose",
            "moonlit" or "bedroom" => "moonlit",
            "botanical" or "living" or "forest" => "botanical",
            "mountains" or "study" => "mountains",
            "butterflies" => "butterflies",
            "ocean" => "ocean",
            _ => "rose"
        };

        public string GetBgColor(string theme) => theme switch
        {
            "living" => "#44352e",
            "study" => "#F5DEB3",
            "bedroom" => "#FFE4B5",
            "rose" => "#fff6f1",
            "moonlit" => "#1b1d24",
            "botanical" => "#f5f0e4",
            "mountains" => "#e8eef4",
            "butterflies" => "#f3edfa",
            "ocean" => "#1d2025",
            "default" => "#FFFFFF",
            _ => "#FFFFFF"
        };

        public string GetTextColor(string theme) => theme switch
        {
            "living" => "#f5d8ae",
            "study" => "#654321",
            "bedroom" => "#A0522D",
            "rose" => "#4a2d2b",
            "moonlit" => "#f3eadb",
            "botanical" => "#3d4639",
            "mountains" => "#2d3d50",
            "butterflies" => "#453954",
            "ocean" => "#f2e8d9",
            "default" => "#333333",
            _ => "#333333"
        };

        public string GetAccentColor(string theme) => theme switch
        {
            "living" => "#e0c3a3",
            "study" => "#765500",
            "bedroom" => "#8b3f12",
            "rose" => "#8e3e3a",
            "moonlit" => "#d8c29d",
            "botanical" => "#526542",
            "mountains" => "#3f5f7a",
            "butterflies" => "#674a85",
            "ocean" => "#ed786d",
            "default" => "#325092",
            _ => "#325092"
        };

        public string GetBorderColor(string theme) => theme switch
        {
            "living" => "#d5b397",
            "study" => "#B8860B",
            "bedroom" => "#CD853F",
            "rose" => "#c79283",
            "moonlit" => "#6a6260",
            "botanical" => "#b6ad92",
            "mountains" => "#9aafc1",
            "butterflies" => "#bba8d2",
            "ocean" => "#75675c",
            "default" => "#CCCCCC",
            _ => "#CCCCCC"
        };

        public string GetShadowColor(string theme) => theme switch
        {
            "living" => "rgb(187, 183, 180, 0.3)",
            "study" => "rgba(255, 215, 0, 0.3)",
            "bedroom" => "rgba(255, 165, 0, 0.3)",
            "rose" => "rgba(142, 62, 58, 0.18)",
            "moonlit" => "rgba(216, 194, 157, 0.18)",
            "botanical" => "rgba(104, 122, 92, 0.18)",
            "mountains" => "rgba(102, 133, 161, 0.18)",
            "butterflies" => "rgba(146, 117, 181, 0.18)",
            "ocean" => "rgba(187, 73, 62, 0.18)",
            "default" => "rgba(0, 0, 0, 0.1)",
            _ => "rgba(0, 0, 0, 0.1)"
        };
    }
}