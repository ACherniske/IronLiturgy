using System;
using System.Collections.Generic;

namespace IronLiturgy.Core
{
    /// <summary>The settings screen's ten keys: the left edge top to bottom, then the right edge top to bottom.</summary>
    public enum ScreenKey { Row0, Row1, Row2, Row3, Row4, Up, Down, Spare, Page, Reset }

    /// <summary>What a key press did, for the screen's flash, click and sound.</summary>
    public enum MenuResult { None, Picked, Changed, AtEnd, Ran, Paged, ResetDone, Unavailable }

    /// <summary>One page of the screen: a title for the footer and up to five rows. Pages are data.</summary>
    public sealed class ScreenPage
    {
        public const int MaxRows = 5;

        public string Title { get; }
        public SettingId[] Rows { get; }

        public ScreenPage(string title, params SettingId[] rows)
        {
            if (rows == null || rows.Length > MaxRows)
                throw new ArgumentException($"a page holds at most {MaxRows} rows", nameof(rows));
            Title = title ?? "";
            Rows = rows;
        }
    }

    /// <summary>
    /// The settings screen's keys (design D6.2). A row key picks the row beside it; ▲ ▼ step the picked
    /// row (an action row runs either way); the spare does nothing; PAGE goes to the next page, wrapping,
    /// and picks its first row; RESET puts the picked row, and only it, back to its default. Nothing is
    /// picked until a row key or PAGE is pressed. A row that doesn't count now (<see cref="SettingsModel.IsActive"/>,
    /// design 13.2) won't pick, and ▲ ▼ RESET leave it alone: <see cref="MenuResult.Unavailable"/>. Whether the keys are live (latched open, powered) is the
    /// screen unit's call, not this class's.
    /// </summary>
    public sealed class ScreenMenu
    {
        /// <summary>The three settings pages (design D6.1, 13): five, five and one row. One shared, read-only list.</summary>
        public static IReadOnlyList<ScreenPage> SettingsPages { get; } = Array.AsReadOnly(new[]
        {
            new ScreenPage("SETTINGS", SettingId.Drive, SettingId.Twist, SettingId.Aim, SettingId.LockCone, SettingId.Range),
            new ScreenPage("SETTINGS", SettingId.InvertPitch, SettingId.Sway, SettingId.Shake, SettingId.Vignette, SettingId.Volume),
            new ScreenPage("SETTINGS", SettingId.RecenterSeat, SettingId.RideJolt),   // CHECKLIST left the screen (design 13): the clipboard's later
        });

        public SettingsModel Model { get; }
        public IReadOnlyList<ScreenPage> Pages { get; }

        /// <summary>The page shown, from 0.</summary>
        public int Page { get; private set; }

        /// <summary>The picked slot on this page, or -1 for none.</summary>
        public int Picked { get; private set; } = -1;

        public ScreenPage CurrentPage => Pages[Page];

        /// <summary>The picked row's setting, or null when nothing is picked.</summary>
        public SettingId? PickedId => Picked >= 0 && Picked < CurrentPage.Rows.Length ? CurrentPage.Rows[Picked] : (SettingId?)null;

        public ScreenMenu(SettingsModel model, IReadOnlyList<ScreenPage> pages)
        {
            Model = model ?? throw new ArgumentNullException(nameof(model));
            if (pages == null || pages.Count == 0) throw new ArgumentException("the screen needs a page", nameof(pages));
            Pages = pages;
        }

        public MenuResult Press(ScreenKey key)
        {
            switch (key)
            {
                case ScreenKey.Row0:
                case ScreenKey.Row1:
                case ScreenKey.Row2:
                case ScreenKey.Row3:
                case ScreenKey.Row4:
                    int slot = key - ScreenKey.Row0;
                    if (slot >= CurrentPage.Rows.Length) return MenuResult.None;
                    if (!Model.IsActive(CurrentPage.Rows[slot])) return MenuResult.Unavailable;   // design 13.2: it stays unpicked
                    Picked = slot;
                    return MenuResult.Picked;

                case ScreenKey.Up:
                case ScreenKey.Down:
                    var id = PickedId;
                    if (id == null) return MenuResult.None;
                    if (!Model.IsActive(id.Value)) return MenuResult.Unavailable;
                    switch (Model.Step(id.Value, key == ScreenKey.Up ? +1 : -1))
                    {
                        case StepResult.Changed: return MenuResult.Changed;
                        case StepResult.Ran: return MenuResult.Ran;
                        default: return MenuResult.AtEnd;
                    }

                case ScreenKey.Page:
                    Page = (Page + 1) % Pages.Count;
                    Picked = CurrentPage.Rows.Length > 0 ? 0 : -1;
                    return MenuResult.Paged;

                case ScreenKey.Reset:
                    var rid = PickedId;
                    if (rid == null) return MenuResult.None;
                    if (!Model.IsActive(rid.Value)) return MenuResult.Unavailable;
                    // Already at its default (or the RECENTER action): nothing moved, so the dull click.
                    return Model.Reset(rid.Value) ? MenuResult.ResetDone : MenuResult.AtEnd;

                default:
                    return MenuResult.None;   // the spare
            }
        }
    }
}
