using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TrueHDR.Core.Models;
using TrueHDRPhotoConverter.Services;

namespace TrueHDRPhotoConverter.Views;

public static class SummaryDialog
{
    public static async Task ShowAsync(
        ProcessingSummary summary,
        XamlRoot xamlRoot,
        LocalizationService loc,
        ElementTheme requestedTheme)
    {
        bool hasOutput = !string.IsNullOrEmpty(summary.OutputDirectory) && Directory.Exists(summary.OutputDirectory);
        bool hasLogs = !string.IsNullOrEmpty(summary.MainLogPath) && File.Exists(summary.MainLogPath);

        string outputLabel = loc.Get("Dlg_OpenOutputBtn");
        string logsLabel = loc.Get("Dlg_OpenLogsBtn");
        string closeLabel = loc.Get("Dlg_CloseBtn");

        // Size the dialog itself to fit all visible equal-* buttons cleanly without overriding Button styles
        // (overriding PrimaryButtonStyle with MinWidth fights ContentDialog's PrimaryAsDefaultButton VisualState).
        int visibleButtons = 1 + (hasOutput ? 1 : 0) + (hasLogs ? 1 : 0);
        int maxChars = Math.Max(closeLabel.Length, Math.Max(hasOutput ? outputLabel.Length : 0, hasLogs ? logsLabel.Length : 0));
        double perButtonWidth = Math.Max(160.0, maxChars * 9.5 + 40.0);
        double commandWidth = visibleButtons * perButtonWidth + Math.Max(0, visibleButtons - 1) * 8.0;
        double contentWidth = Math.Max(520.0, commandWidth);
        double dialogWidth = contentWidth + 50.0; // 24px left + 24px right ContentDialogPadding + 2px border

        var panel = new StackPanel { Spacing = 10, Width = contentWidth };

        if (!string.IsNullOrWhiteSpace(summary.Message))
        {
            panel.Children.Add(new TextBlock
            {
                Text = summary.Message,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        panel.Children.Add(new TextBlock
        {
            Text = loc.Format(
                "Summary_Body",
                summary.ProcessedImages,
                summary.TotalImages,
                summary.SucceededOutputs,
                summary.CleanOutputs,
                summary.RecoveredOutputs,
                summary.FailedOutputs,
                loc.FormatDuration(summary.Elapsed)),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 22,
        });

        if (summary.FailureDetails.Count > 0)
        {
            var box = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 160,
                Text = string.Join(Environment.NewLine, summary.FailureDetails.Take(25)),
            };
            panel.Children.Add(box);
        }

        var dialog = new ContentDialog
        {
            Title = loc.GetOutcomeHeadline(summary.Outcome),
            Content = panel,
            CloseButtonText = closeLabel,
            XamlRoot = xamlRoot,
            RequestedTheme = requestedTheme,
        };
        dialog.Resources["ContentDialogMinWidth"] = dialogWidth;
        dialog.Resources["ContentDialogMaxWidth"] = dialogWidth;

        if (hasOutput)
        {
            dialog.PrimaryButtonText = outputLabel;
            dialog.DefaultButton = ContentDialogButton.Primary;
        }
        if (hasLogs)
        {
            dialog.SecondaryButtonText = logsLabel;
        }

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && !string.IsNullOrEmpty(summary.OutputDirectory))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{summary.OutputDirectory}\"") { UseShellExecute = true });
        }
        else if (result == ContentDialogResult.Secondary && !string.IsNullOrEmpty(summary.MainLogPath))
        {
            string? logDir = Path.GetDirectoryName(summary.MainLogPath);
            if (!string.IsNullOrEmpty(logDir))
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{logDir}\"") { UseShellExecute = true });
        }
    }
}
