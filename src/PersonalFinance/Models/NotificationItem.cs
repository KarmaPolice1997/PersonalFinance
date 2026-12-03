namespace AtomFinance.WinUI.Models;

public record NotificationItem(
    string Title,
    string Message,
    string TimeText,
    string Glyph,
    Tone Tone
);
