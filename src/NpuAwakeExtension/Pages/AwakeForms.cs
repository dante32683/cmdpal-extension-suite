using System.Text.Json.Nodes;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using NpuTools.Awake.Commands;
using NpuTools.Awake.Models;
using NpuTools.Awake.Services;

namespace NpuTools.Awake.Pages;

internal sealed partial class AwakeForPage : DynamicListPage
{
    private readonly AwakeService _awakeService;
    private IListItem[] _items;

    public AwakeForPage(AwakeService awakeService)
    {
        _awakeService = awakeService;
        Id = "com.local.nputools.awake.for";
        Title = "Awake For...";
        Name = "Open";
        Icon = AwakeVisuals.Clock;
        PlaceholderText = "Type minutes, then press Enter";
        _items = BuildItems(string.Empty);
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        _items = BuildItems(newSearch.Trim());
        RaiseItemsChanged(_items.Length);
    }

    public override IListItem[] GetItems() => _items;

    private IListItem[] BuildItems(string query)
    {
        var items = new List<IListItem>();
        if (int.TryParse(query, out int minutes) && minutes > 0)
        {
            items.Add(new ListItem(new AwakeForMinutesCommand(_awakeService, minutes))
            {
                Title = $"Start for {minutes} minute(s)",
                Subtitle = "Press Enter to submit typed duration",
                Icon = AwakeVisuals.Clock,
                Tags = [AwakeVisuals.StatusTag("typed")],
            });
        }
        else if (!string.IsNullOrWhiteSpace(query))
        {
            items.Add(new ListItem(new NoOpCommand())
            {
                Title = "Type a positive number of minutes",
                Subtitle = $"Could not use: {query}",
                Icon = AwakeVisuals.Clock,
                Tags = [AwakeVisuals.WarningTag("invalid")],
            });
        }

        int[] presets = [15, 30, 60, 90, 120, 240];
        foreach (int preset in presets)
        {
            items.Add(new ListItem(new AwakeForMinutesCommand(_awakeService, preset))
            {
                Title = $"{preset} minutes",
                Subtitle = preset == _awakeService.GetSettings().DefaultDurationMinutes ? "Default duration" : "Preset duration",
                Icon = AwakeVisuals.Clock,
                Tags = [AwakeVisuals.MutedTag("preset")],
                TextToSuggest = preset.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });
        }

        return items.ToArray();
    }
}

internal sealed partial class AwakeForForm : FormContent
{
    private readonly AwakeService _awakeService;

    public AwakeForForm(AwakeService awakeService)
    {
        _awakeService = awakeService;
        var settings = awakeService.GetSettings();
        TemplateJson = $$"""
{
  "$schema": "http://adaptivecards.io/schemas/adaptive-card.json",
  "type": "AdaptiveCard",
  "version": "1.6",
  "body": [
    { "type": "TextBlock", "text": "Awake For", "weight": "Bolder", "size": "Medium", "wrap": true },
    { "type": "Input.Number", "id": "minutes", "label": "Duration in minutes", "min": 1, "max": 1440, "value": {{settings.DefaultDurationMinutes}} }
  ],
  "actions": [{ "type": "Action.Submit", "title": "Start Awake" }]
}
""";
    }

    public override CommandResult SubmitForm(string payload)
    {
        int minutes = ReadInt(payload, "minutes", _awakeService.GetSettings().DefaultDurationMinutes);
        if (minutes <= 0)
        {
            return CommandResult.ShowToast("Enter a positive duration.");
        }

        bool ok = _awakeService.SetOverride(new AwakeOverride { Mode = "timed", ExpiryEpochSeconds = AwakeTime.FromMinutes(minutes) });
        return CommandResult.ShowToast(ok ? $"PC will stay awake for {minutes} minute(s)." : "Awake keeper could not be started.");
    }

    private static int ReadInt(string payload, string name, int fallback)
    {
        try
        {
            string? raw = JsonNode.Parse(payload)?[name]?.ToString();
            return int.TryParse(raw, out int value) ? value : fallback;
        }
        catch
        {
            return fallback;
        }
    }
}

internal sealed partial class AwakeUntilPage : DynamicListPage
{
    private readonly AwakeService _awakeService;
    private IListItem[] _items;

    public AwakeUntilPage(AwakeService awakeService)
    {
        _awakeService = awakeService;
        Id = "com.local.nputools.awake.until";
        Title = "Awake Until";
        Name = "Open";
        Icon = AwakeVisuals.Calendar;
        PlaceholderText = "Type a time like 17:30, then press Enter";
        _items = BuildItems(string.Empty);
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        _items = BuildItems(newSearch.Trim());
        RaiseItemsChanged(_items.Length);
    }

    public override IListItem[] GetItems() => _items;

    private IListItem[] BuildItems(string query)
    {
        var items = new List<IListItem>();
        if (!string.IsNullOrWhiteSpace(query))
        {
            long? epoch = AwakeTime.ParseUntilToEpoch(query);
            items.Add(epoch is null
                ? new ListItem(new NoOpCommand())
                {
                    Title = "Use HH:mm, like 17:30",
                    Subtitle = $"Could not use: {query}",
                    Icon = AwakeVisuals.Calendar,
                    Tags = [AwakeVisuals.WarningTag("invalid")],
                }
                : new ListItem(new AwakeUntilTimeCommand(_awakeService, query))
                {
                    Title = $"Start until {query}",
                    Subtitle = "Press Enter to submit typed time",
                    Icon = AwakeVisuals.Calendar,
                    Tags = [AwakeVisuals.StatusTag("typed")],
                });
        }

        string[] presets = [_awakeService.GetSettings().DefaultUntilTime, "12:00", "17:00", "18:00", "22:00"];
        foreach (string preset in presets.Distinct())
        {
            items.Add(new ListItem(new AwakeUntilTimeCommand(_awakeService, preset))
            {
                Title = preset,
                Subtitle = "Preset local time",
                Icon = AwakeVisuals.Calendar,
                Tags = [AwakeVisuals.MutedTag("preset")],
                TextToSuggest = preset,
            });
        }

        return items.ToArray();
    }
}

internal sealed partial class AwakeUntilForm : FormContent
{
    private readonly AwakeService _awakeService;

    public AwakeUntilForm(AwakeService awakeService)
    {
        _awakeService = awakeService;
        string defaultTime = awakeService.GetSettings().DefaultUntilTime;
        TemplateJson = $$"""
{
  "$schema": "http://adaptivecards.io/schemas/adaptive-card.json",
  "type": "AdaptiveCard",
  "version": "1.6",
  "body": [
    { "type": "TextBlock", "text": "Awake Until", "weight": "Bolder", "size": "Medium", "wrap": true },
    { "type": "Input.Text", "id": "time", "label": "Local time", "placeholder": "17:30", "value": "{{defaultTime}}", "isRequired": true, "errorMessage": "Use HH:mm, like 17:30." }
  ],
  "actions": [{ "type": "Action.Submit", "title": "Start Awake" }]
}
""";
    }

    public override CommandResult SubmitForm(string payload)
    {
        string time = ReadString(payload, "time", _awakeService.GetSettings().DefaultUntilTime);
        long? epoch = AwakeTime.ParseUntilToEpoch(time);
        if (epoch is null)
        {
            return CommandResult.ShowToast("Use HH:mm, like 17:30.");
        }

        bool ok = _awakeService.SetOverride(new AwakeOverride { Mode = "until", ExpiryEpochSeconds = epoch });
        return CommandResult.ShowToast(ok ? $"PC will stay awake until {time}." : "Awake keeper could not be started.");
    }

    private static string ReadString(string payload, string name, string fallback)
    {
        try
        {
            return JsonNode.Parse(payload)?[name]?.ToString() ?? fallback;
        }
        catch
        {
            return fallback;
        }
    }
}
